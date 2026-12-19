namespace Relay.Core.Features.Assignments.Contracts.Commands.ReassignChildrenOwner;

/// <summary>Replace <see cref="FromGuid"/> with <see cref="ToGuid"/> as Responsible of the direct sub-tasks.</summary>
public sealed record ReassignChildrenOwnerRequest(Guid FromGuid, Guid ToGuid);

/// <summary><see cref="Skipped"/> are the matching sub-tasks the caller may not change.</summary>
public sealed record ReassignChildrenOwnerResponse(int Changed, int Skipped);
