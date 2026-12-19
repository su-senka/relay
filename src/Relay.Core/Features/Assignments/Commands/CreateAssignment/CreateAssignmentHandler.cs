using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Validation;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;

using Relay.Core.Features.Mentions;

namespace Relay.Core.Features.Assignments.Commands.CreateAssignment;

public class CreateAssignmentHandler(
    IUnitOfWork unitOfWork,
    IAssignmentDomainService domainService,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext,
    IRichRefNormalizer? refs = null,
    IMentionService? mentions = null,
    MentionOutcome? outcome = null)
    : IRequestHandler<CreateAssignmentCommand, CreateAssignmentResponse>
{
    public async Task<CreateAssignmentResponse> Handle(CreateAssignmentCommand request, CancellationToken cancellationToken)
    {
        var requestBo = ToCreateAssignmentRequestBo(request.Request, request.UserGuid);
        if (refs is not null)
            requestBo.Description = await refs.NormalizeAsync(requestBo.Description, null, cancellationToken);

        // People the Description mentions who aren't in the form go in as Informed;
        // the creation notice job sends their Mention.
        if (mentions is not null && Guid.TryParse(requestBo.CreatedByGuid, out var creator))
        {
            var inForm = new[] { requestBo.ResponsibleGuid }.Concat(requestBo.SolverGuids).Concat(requestBo.CoworkerGuids).Concat(requestBo.InformedGuids)
                .Select(g => Guid.TryParse(g, out var guid) ? guid : Guid.Empty).ToHashSet();
            var outsiders = mentions.NewMentions(null, requestBo.Description, creator).Where(g => !inForm.Contains(g)).ToList();
            requestBo.InformedGuids = [.. requestBo.InformedGuids, .. outsiders.Select(g => g.ToString())];
            await mentions.RecordAddedAsync(outsiders);
        }

        int resultId;
        try
        {
            resultId = await CreateAssignment(requestBo);
        }
        catch (Exception ex) when (ex is MissingCreatorDepartmentException or ParentMissingDepartmentException)
        {
            throw new ValidationException(ex.Message);
        }

        return resultId == 0
            ? throw new InvalidOperationException("Failed creating new Assignment")
            : new CreateAssignmentResponse { Id = resultId, AddedInformed = outcome?.AddedInformed ?? [] };
    }

    private async Task<int> CreateAssignment(CreateAssignmentRequestBo requestBo)
    {
        // No sub-task under a canceled task, and only under an Ongoing one: a parent in review
        // or done would be left with open work.
        if (requestBo.ParentId is int parentId)
        {
            var parentState = await unitOfWork.AssignmentRepository.GetStateAsync(parentId);
            if (parentState == State.Canceled)
                throw new AncestorCanceledException(parentId);
            if (parentState != State.Ongoing)
                throw new ParentNotOngoingException(parentId);
        }

        var people = await EnsurePeopleExistAsync(requestBo);

        var primaryDepartmentId = await ResolveDepartmentIdAsync(requestBo);

        await using var tx = await unitOfWork.BeginTransactionAsync(CancellationToken.None);
        await unitOfWork.AcquireAllocationLockAsync();

        var assignment = await BuildAssignmentAsync(requestBo, people, primaryDepartmentId);

        await unitOfWork.AssignmentRepository.AddWithoutSaveAsync(assignment);

        await unitOfWork.AssignmentRepository.SaveChangesAsync();

        RaiseCreationEvents(assignment);

        await domainService.RecomputeAncestorProgressAsync(assignment.HierarchyPath);

        if (requestBo.ReservedNumberGuid != null)
            await SetReservationUsed(new Guid(requestBo.ReservedNumberGuid), assignment.Id);

        await unitOfWork.AssignmentRepository.SaveChangesAsync();

        await tx.CommitAsync();

        return assignment.Id;
    }

    private void RaiseCreationEvents(Assignment assignment)
    {
        auditContext.Actor = currentUser.GetActor(assignment.CreatedByGuid);

        auditContext.Raise(new AssignmentCreated(assignment.Id, assignment.Code, assignment.Name));

        if (assignment.ParentId is int parentId)
            auditContext.Raise(new SubAssignmentCreated(parentId, assignment.Code, assignment.Name));
    }

    private async Task<Dictionary<Guid, Person>> EnsurePeopleExistAsync(CreateAssignmentRequestBo requestBo)
    {
        var allGuidStrings = new List<string> { requestBo.CreatedByGuid };

        if (!string.IsNullOrWhiteSpace(requestBo.ResponsibleGuid))
            allGuidStrings.Add(requestBo.ResponsibleGuid);

        allGuidStrings.AddRange(requestBo.SolverGuids);
        allGuidStrings.AddRange(requestBo.CoworkerGuids);
        allGuidStrings.AddRange(requestBo.InformedGuids);

        foreach (var guid in allGuidStrings)
            await unitOfWork.PeopleRepository.TryCreateAsync(guid);

        var guids = allGuidStrings
            .Select(g => new Guid(g))
            .Distinct()
            .ToList();

        return await unitOfWork.PeopleRepository.GetByGuidsAsync(guids);
    }

    private async Task<Assignment> BuildAssignmentAsync(CreateAssignmentRequestBo createBo, Dictionary<Guid, Person> people, int primaryDepartmentId)
    {
        var assignment = MapBase(createBo);
        assignment.SetPrimaryDepartment(primaryDepartmentId);

        AttachDepartments(assignment, createBo);
        AttachSolvers(assignment, createBo, people);
        AttachCoworkers(assignment, createBo, people);
        AttachInformedPeople(assignment, createBo, people);

        if (createBo.PositionId is int functionId)
        {
            var function = await PositionGuard.LoadForAsync(
                unitOfWork.PositionsRepository, functionId, createBo.ParentId is null, primaryDepartmentId);
            assignment.SetPosition(function.Id);
        }

        await AttachSectionsAsync(assignment, createBo);
        await AddTagsAsync(assignment, createBo);
        await domainService.BuildHierarchyPathAsync(assignment, createBo.ParentId);

        await domainService.GenerateCodeAsync(assignment, primaryDepartmentId, createBo.ReservedNumberGuid);

        return assignment;
    }

    private async Task AddTagsAsync(Assignment assignment, CreateAssignmentRequestBo createBo)
    {
        var tagNames = createBo.Tags.Select(t => t.Name.ToLower()).ToList();
        assignment.SetTags(await GetOrAddTagsAsync(tagNames));
    }

    private static Assignment MapBase(CreateAssignmentRequestBo assignmentBo)
        => Assignment.Create(
            createdByGuid: Guid.Parse(assignmentBo.CreatedByGuid),
            name: assignmentBo.Name,
            description: assignmentBo.Description,
            year: assignmentBo.Year,
            level: 0, // set from the hierarchy path in BuildAssignmentAsync
            parentId: assignmentBo.ParentId,
            categoryId: assignmentBo.CategoryId,
            dateStarted: assignmentBo.DateStarted,
            dateOfExpectedCompletion: assignmentBo.DateOfExpectedCompletion,
            percentFinished: assignmentBo.PercentFinished,
            dateCreated: DateTime.UtcNow,

            responsibleGuid: string.IsNullOrWhiteSpace(assignmentBo.ResponsibleGuid)
                ? null
                : Guid.Parse(assignmentBo.ResponsibleGuid));

    private static void AttachDepartments(Assignment assignment, CreateAssignmentRequestBo assignmentBo)
    {
        foreach (var id in assignmentBo.DepartmentIds)
            assignment.AddDepartment(id);
    }

    private static void AttachSolvers(Assignment assignment, CreateAssignmentRequestBo createBo, Dictionary<Guid, Person> people)
    {
        foreach (var item in createBo.SolverGuids)
        {
            var guid = new Guid(item);
            if (!people.TryGetValue(guid, out var person))
                continue;

            assignment.AddParticipant(person.GUID, Relationship.Solver, person);
        }
    }

    private static void AttachCoworkers(Assignment assignment, CreateAssignmentRequestBo assignmentBo, Dictionary<Guid, Person> people)
    {
        foreach (var id in assignmentBo.CoworkerGuids)
        {
            var guid = new Guid(id);
            if (!people.TryGetValue(guid, out var person))
                continue;

            assignment.AddParticipant(person.GUID, Relationship.Coworker, person);
        }
    }

    private static void AttachInformedPeople(Assignment assignment, CreateAssignmentRequestBo assignmentBo, Dictionary<Guid, Person> people)
    {
        foreach (var item in assignmentBo.InformedGuids)
        {
            var guid = new Guid(item);
            if (!people.TryGetValue(guid, out var person))
                continue;

            assignment.AddParticipant(person.GUID, Relationship.Informed, person);
        }
    }

    private async Task AttachSectionsAsync(Assignment assignment, CreateAssignmentRequestBo assignmentBo)
    {
        foreach (var item in assignmentBo.SectionIds)
        {
            var section = await unitOfWork.SectionsRepository.GetByIdAsync(item);
            assignment.AddSection(section);
        }
    }

    private async Task<List<Tag>> GetOrAddTagsAsync(IEnumerable<string> tagNames)
    {
        var names = tagNames
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var exising = await unitOfWork.TagRepository.GetTagsByNamesAsync(names);

        var existingNames = new HashSet<string>(exising.Select(t => t.Name), StringComparer.OrdinalIgnoreCase);

        var newTags = names
            .Where(n => !existingNames.Contains(n))
            .Select(n => new Tag { Name = n.ToLower() })
            .ToList();

        return exising.Concat(newTags).ToList();
    }

    private async Task<int> ResolveDepartmentIdAsync(CreateAssignmentRequestBo requestBo)
    {
        if (requestBo.ParentId == null)
        {
            var creatorGuid = Guid.Parse(requestBo.CreatedByGuid);
            var creator = await unitOfWork.PeopleRepository.GetByGuidWithDepartmentAsync(creatorGuid);

            return creator.DepartmentId ?? throw new MissingCreatorDepartmentException(creatorGuid);
        }
        else
        {
            var parentDepartmentId = await unitOfWork.AssignmentRepository.GetDepartmentIdAsync(requestBo.ParentId.Value);

            return parentDepartmentId ?? throw new ParentMissingDepartmentException(requestBo.ParentId.Value);
        }
    }

    // Only the chosen reservation, the primary department's own: the departments the task is shared with keep
    // their numbers. Checked again under the allocation lock,
    // in case someone took it since validation.
    private async Task SetReservationUsed(Guid guid, int assignmentId)
    {
        var reservation = await unitOfWork.ReservationsRepository.GetReservationByGuidAsync(guid);
        if (reservation.AssignmentId is not null)
            throw new ValidationException(AssignmentRules.ReservationUsed);

        reservation.AssignmentId = assignmentId;
        await unitOfWork.ReservationsRepository.UpdateMultipleReservedNumbersAsync([reservation]);
    }

    private static List<string> Canonical(IEnumerable<string> guids)
        => AssignmentRules.DistinctGuids(guids).Select(g => g.ToString()).ToList();

    private static CreateAssignmentRequestBo ToCreateAssignmentRequestBo(CreateAssignmentRequest request, string userGuid)
    {
        return new CreateAssignmentRequestBo
        {
            CreatedByGuid = userGuid,
            DateStarted = request.DateStarted,
            PercentFinished = request.PercentFinished,
            ReservedNumberGuid = request.ReservedNumberGuid,
            ParentId = request.ParentId,
            Year = request.Year,
            Level = request.Level,
            Name = request.Name,
            DateOfExpectedCompletion = request.DateOfExpectedCompletion,
            CategoryId = request.CategoryId,
            // Description goes through the same rich-text policy as a comment.
            Description = RichHtmlPolicy.Sanitize(request.Description),
            SectionIds = request.SectionIds,
            ResponsibleGuid = request.ResponsibleGuid,
            PositionId = request.PositionId,
            SolverGuids = Canonical(request.SolverGuids),
            CoworkerGuids = Canonical(request.CoworkersGuids),
            InformedGuids = Canonical(request.InformedGuids),
            DepartmentIds = request.DepartmentIds,
            Tags = request.Tags.Select(t => new CreateAssignmentTagRequestBo
            {
                Id = t.Id,
                Name = t.Name
            }).ToList()
        };
    }
}
