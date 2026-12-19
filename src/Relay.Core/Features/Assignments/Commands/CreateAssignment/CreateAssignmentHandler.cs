using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;

namespace Relay.Core.Features.Assignments.Commands.CreateAssignment;

public class CreateAssignmentHandler(
    IUnitOfWork unitOfWork,
    IAssignmentDomainService domainService,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext)
    : IRequestHandler<CreateAssignmentCommand, CreateAssignmentResponse>
{
    public async Task<CreateAssignmentResponse> Handle(CreateAssignmentCommand request, CancellationToken cancellationToken)
    {
        var requestBo = ToCreateAssignmentRequestBo(request.Request, request.UserGuid);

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
            : new CreateAssignmentResponse { Id = resultId };
    }

    private async Task<int> CreateAssignment(CreateAssignmentRequestBo requestBo)
    {
        var people = await EnsurePeopleExistAsync(requestBo);

        var primaryDepartmentId = await ResolveDepartmentIdAsync(requestBo);

        var assignment = await BuildAssignmentAsync(requestBo, people, primaryDepartmentId);

        await using var tx = await unitOfWork.BeginTransactionAsync(CancellationToken.None);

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

        await AttachSectionsAsync(assignment, createBo);
        await AddTagsAsync(assignment, createBo);
        await domainService.BuildHierarchyPathAsync(assignment, createBo.ParentId);

        await domainService.GenerateCodeAsync(assignment, primaryDepartmentId, createBo.ReservedNumberGuid, createBo.Code);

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
            level: assignmentBo.Level,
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

    private async Task SetReservationUsed(Guid guid, int assignmentId)
    {
        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(assignmentId);
        var reservation = await unitOfWork.ReservationsRepository.GetReservationByGuidAsync(guid);
        var departmentIds = assignment.AssignmentDepartments.Select(x => x.DepartmentId);

        List<ReservedNumber> toUpdate = [];

        foreach (var departmentId in departmentIds)
        {
            await MapAssignmentToReservation(assignmentId, reservation, toUpdate, departmentId);
        }

        await unitOfWork.ReservationsRepository.UpdateMultipleReservedNumbersAsync(toUpdate);
    }

    public async Task MapAssignmentToReservation(int assignmentId, ReservedNumber reservation, List<ReservedNumber> toUpdate, int departmentId)
    {
        var reservationDb = await unitOfWork.ReservationsRepository.GetReservationByNumberAndYearAsync(departmentId, reservation.Number, reservation.Year);
        reservationDb.AssignmentId = assignmentId;
        toUpdate.Add(reservationDb);
    }

    private static CreateAssignmentRequestBo ToCreateAssignmentRequestBo(CreateAssignmentRequest request, string userGuid)
    {
        return new CreateAssignmentRequestBo
        {
            Code = request.Code,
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
            Description = request.Description,
            SectionIds = request.SectionIds,
            ResponsibleGuid = request.ResponsibleGuid,
            SolverGuids = request.SolverGuids,
            CoworkerGuids = request.CoworkersGuids,
            InformedGuids = request.InformedGuids,
            DepartmentIds = request.DepartmentIds,
            Tags = request.Tags.Select(t => new CreateAssignmentTagRequestBo
            {
                Id = t.Id,
                Name = t.Name
            }).ToList()
        };
    }
}
