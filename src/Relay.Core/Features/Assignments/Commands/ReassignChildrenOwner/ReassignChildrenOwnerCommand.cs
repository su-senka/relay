using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.ReassignChildrenOwner;
using Relay.Core.Features.Assignments.Helpers;

namespace Relay.Core.Features.Assignments.Commands.ReassignChildrenOwner;

/// <summary>
/// After a Solver change from A to B: B replaces A as Responsible of the DIRECT sub-tasks A owns
///. Other sub-tasks and deeper levels are never touched; sub-tasks the
/// caller may not change are skipped and counted.
/// </summary>
public record ReassignChildrenOwnerCommand(int ParentId, Guid FromGuid, Guid ToGuid) : IRequest<ReassignChildrenOwnerResponse>;

public sealed class ReassignChildrenOwnerCommandValidator : AbstractValidator<ReassignChildrenOwnerCommand>
{
    public ReassignChildrenOwnerCommandValidator()
    {
        RuleFor(x => x.ParentId).GreaterThan(0);
        RuleFor(x => x.FromGuid).NotEmpty();
        RuleFor(x => x.ToGuid).NotEmpty().NotEqual(x => x.FromGuid);
    }
}

public sealed class ReassignChildrenOwnerHandler(InlineEditSession session, ChildOwnerSelector selector)
    : IRequestHandler<ReassignChildrenOwnerCommand, ReassignChildrenOwnerResponse>
{
    public async Task<ReassignChildrenOwnerResponse> Handle(ReassignChildrenOwnerCommand request, CancellationToken cancellationToken)
    {
        var (changeable, skipped) = await selector.SelectAsync(request.ParentId, request.FromGuid, request.ToGuid);
        var changed = 0;

        // The inline Responsible edit, once per sub-task, in one transaction. A sub-task whose Responsible
        // moved since the read is left alone.
        await session.RunManyAsync(changeable, async a =>
        {
            if (a.ParentId != request.ParentId || a.ResponsibleGuid != request.FromGuid)
                return;
            await session.ChangeResponsibleAsync(a, request.ToGuid);
            changed++;
        }, cancellationToken, people: [request.ToGuid]);

        return new ReassignChildrenOwnerResponse(changed, skipped);
    }
}
