using Relay.Core.Common.Behaviors;

namespace Relay.Core.Features.Teams;

/// <summary>A department's teams are kept by its admins and app admins.</summary>
public sealed class TeamAuthorizer(ITeamAccess access)
    : IAuthorizer<CreateTeamCommand>,
      IAuthorizer<UpdateTeamCommand>,
      IAuthorizer<DeleteTeamCommand>
{
    public const string Denied = "A department's teams are managed by its admins.";

    public Task<AuthorizationResult> AuthorizeAsync(CreateTeamCommand request, CancellationToken cancellationToken)
        => ManagesAsync(request.DepartmentId, cancellationToken);

    public Task<AuthorizationResult> AuthorizeAsync(UpdateTeamCommand request, CancellationToken cancellationToken)
        => OfTeamAsync(request.Id, cancellationToken);

    public Task<AuthorizationResult> AuthorizeAsync(DeleteTeamCommand request, CancellationToken cancellationToken)
        => OfTeamAsync(request.Id, cancellationToken);

    /// <summary>A team the caller may not see is not found, rather than forbidden: its existence is not theirs to learn.</summary>
    private async Task<AuthorizationResult> OfTeamAsync(int id, CancellationToken ct)
        => await ManagesAsync((await access.GetReadableAsync(id, ct)).DepartmentId, ct);

    private async Task<AuthorizationResult> ManagesAsync(int departmentId, CancellationToken ct)
        => await access.CanManageAsync(departmentId, ct) ? AuthorizationResult.Success() : AuthorizationResult.Fail(Denied);
}
