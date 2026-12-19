using System.Text.Json.Serialization;
using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Core.Features.Refs;

// Drawing the chips of one rich text: one request per text, never one
// per chip. People need no call: their name is the text the server wrote on save.

public sealed class ResolveRefsRequest
{
    public List<int> AssignmentIds { get; init; } = [];
}

/// <summary>Every requested id exactly once; one the caller may not open (or deleted) is a stub.</summary>
public sealed class ResolveRefsResponse
{
    public List<AssignmentRefResponse> Assignments { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed class AssignmentRefResponse
{
    public int Id { get; init; }
    public bool Visible { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Code { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AssignmentState? State { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? DateOfExpectedCompletion { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanceledByAncestor { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Solvers { get; init; }

    /// <summary>Null at the top level and when the caller may not open the parent.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AssignmentRefParentResponse? Parent { get; init; }
}

public sealed class AssignmentRefParentResponse
{
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

public record ResolveRefsQuery(IReadOnlyList<int> AssignmentIds) : IRequest<ResolveRefsResponse>
{
    public const int MaxIds = 100;
}

public sealed class ResolveRefsQueryValidator : AbstractValidator<ResolveRefsQuery>
{
    public ResolveRefsQueryValidator()
    {
        RuleFor(x => x.AssignmentIds).NotNull()
            .Must(ids => ids.Count <= ResolveRefsQuery.MaxIds).WithMessage("Too many references.");
        RuleForEach(x => x.AssignmentIds).GreaterThan(0);
    }
}

public sealed class ResolveRefsHandler(
    IUnitOfWork unitOfWork,
    IAssignmentVisibilityResolver visibility,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper) : IRequestHandler<ResolveRefsQuery, ResolveRefsResponse>
{
    public async Task<ResolveRefsResponse> Handle(ResolveRefsQuery request, CancellationToken cancellationToken)
    {
        var ids = request.AssignmentIds.Distinct().ToList();
        if (ids.Count == 0)
            return new ResolveRefsResponse();

        var context = await visibility.ForCallerAsync(cancellationToken);
        var rows = (await unitOfWork.AssignmentRepository.GetAssignmentRefsAsync(ids, context, cancellationToken))
            .ToDictionary(r => r.Id);

        var solverGuids = rows.Values.SelectMany(r => r.SolverGuids).Distinct().ToList();
        var names = solverGuids.Count == 0
            ? new Dictionary<Guid, string>()
            : (await directory.GetPeopleAsync(solverGuids))
                .Select(personsMapper.ToPersonDto)
                .Where(p => Guid.TryParse(p.Guid, out _))
                .GroupBy(p => Guid.Parse(p.Guid))
                .ToDictionary(g => g.Key, g => g.First().DisplayName);

        return new ResolveRefsResponse
        {
            Assignments = ids.Select(id => rows.TryGetValue(id, out var r)
                ? new AssignmentRefResponse
                {
                    Id = id,
                    Visible = true,
                    Code = r.Code,
                    Name = r.Name,
                    State = (AssignmentState)r.State,
                    DateOfExpectedCompletion = r.DateOfExpectedCompletion,
                    CanceledByAncestor = r.CanceledByAncestor,
                    Solvers = r.SolverGuids.Select(g => names.TryGetValue(g, out var n) ? n : null).OfType<string>().ToList(),
                    Parent = r.Parent is { } p ? new AssignmentRefParentResponse { Code = p.Code, Name = p.Name } : null,
                }
                : new AssignmentRefResponse { Id = id, Visible = false }).ToList(),
        };
    }
}
