using FluentValidation;
using FluentValidation.Results;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Teams;

// "Teams": kept by the admins of the team's department and app admins
// (TeamAuthorizer). Tasks never change with a team: a team adds its members as individuals.

/// <summary>A new team with its first members, in one save.</summary>
public record CreateTeamCommand(int DepartmentId, string Name, string? Description, IReadOnlyList<Guid>? MemberGuids = null) : IRequest<int>;

/// <summary>Renames the team; with <paramref name="MemberGuids"/> its members become exactly those, in the same save.</summary>
public record UpdateTeamCommand(int Id, string Name, string? Description, IReadOnlyList<Guid>? MemberGuids = null) : IRequest;

public record DeleteTeamCommand(int Id) : IRequest;

internal static class TeamRules
{
    public const string NameRequired = "Fill in the team name.";
    public static readonly string NameTooLong = $"The name can be at most {Team.NameLength} characters.";
    public static readonly string DescriptionTooLong = $"The description can be at most {Team.DescriptionLength} characters.";
    public const string NameTaken = "The department already has a team with this name.";

    public static void Name<T>(AbstractValidator<T> v, Func<T, string> name, Func<T, string?> description)
    {
        v.RuleFor(x => name(x)).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage(NameRequired).OverridePropertyName("name");
        v.RuleFor(x => name(x)).Must(n => (n ?? "").Trim().Length <= Team.NameLength).WithMessage(NameTooLong).OverridePropertyName("name");
        v.RuleFor(x => description(x)).Must(d => (d ?? "").Trim().Length <= Team.DescriptionLength)
            .WithMessage(DescriptionTooLong).OverridePropertyName("description");
    }

    public static string? Clean(string? description) => string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}

public sealed class CreateTeamCommandValidator : AbstractValidator<CreateTeamCommand>
{
    public CreateTeamCommandValidator() => TeamRules.Name(this, x => x.Name, x => x.Description);
}

public sealed class UpdateTeamCommandValidator : AbstractValidator<UpdateTeamCommand>
{
    public UpdateTeamCommandValidator() => TeamRules.Name(this, x => x.Name, x => x.Description);
}

public sealed class TeamCommandHandler(ITeamRepository teams, IUnitOfWork unitOfWork, ITeamAccess access)
    : IRequestHandler<CreateTeamCommand, int>,
      IRequestHandler<UpdateTeamCommand>,
      IRequestHandler<DeleteTeamCommand>
{
    public async Task<int> Handle(CreateTeamCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        await EnsureNameFreeAsync(request.DepartmentId, name, null, cancellationToken);

        var team = new Team
        {
            DepartmentId = request.DepartmentId,
            Name = name,
            Description = TeamRules.Clean(request.Description),
            CreatedByGuid = access.CallerGuid,
            CreatedAtUtc = DateTime.UtcNow,
        };
        var members = Distinct(request.MemberGuids).ToList();
        await EnsurePeopleAsync(members);
        foreach (var person in members)
            AddMember(team, person);
        teams.Add(team);
        await teams.SaveChangesAsync(cancellationToken);
        return team.Id;
    }

    public async Task Handle(UpdateTeamCommand request, CancellationToken cancellationToken)
    {
        var team = await GetAsync(request.Id, cancellationToken);
        var name = request.Name.Trim();
        await EnsureNameFreeAsync(team.DepartmentId, name, team.Id, cancellationToken);

        var wanted = request.MemberGuids is null ? null : Distinct(request.MemberGuids).ToHashSet();
        var joining = wanted?.Where(p => team.Members.All(m => m.PersonGuid != p)).ToList() ?? [];
        await EnsurePeopleAsync(joining);

        team.Name = name;
        team.Description = TeamRules.Clean(request.Description);
        if (wanted is not null)
        {
            team.Members.RemoveAll(m => !wanted.Contains(m.PersonGuid));
            foreach (var person in joining)
                AddMember(team, person);
        }
        await teams.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(DeleteTeamCommand request, CancellationToken cancellationToken)
    {
        teams.Remove(await GetAsync(request.Id, cancellationToken));
        await teams.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Anyone from the directory, as on a task: a person who never signed in gets their row first.
    /// Before the team changes, as each row is saved at once and would take a half-made change with it.
    /// </summary>
    private async Task EnsurePeopleAsync(IEnumerable<Guid> people)
    {
        foreach (var person in people)
            await unitOfWork.PeopleRepository.TryCreateAsync(person.ToString());
    }

    private void AddMember(Team team, Guid person)
        => team.Members.Add(new TeamMember { PersonGuid = person, AddedByGuid = access.CallerGuid, AddedAtUtc = DateTime.UtcNow });

    private static IEnumerable<Guid> Distinct(IReadOnlyList<Guid>? people) => (people ?? []).Where(g => g != Guid.Empty).Distinct();

    private async Task<Team> GetAsync(int id, CancellationToken ct)
        => await teams.GetAsync(id, ct) ?? throw new KeyNotFoundException($"Team {id} not found.");

    private async Task EnsureNameFreeAsync(int departmentId, string name, int? exceptId, CancellationToken ct)
    {
        if (await teams.NameTakenAsync(departmentId, name, exceptId, ct))
            throw new ValidationException([new ValidationFailure("name", TeamRules.NameTaken)]);
    }
}
