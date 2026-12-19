using FluentValidation;
using FluentValidation.Results;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Assignments.Commands.Links;

// "Related to": added and removed from either task, recorded in the
// history of both.

/// <summary>Links <paramref name="Id"/> with <paramref name="TargetId"/>; answers the new link's id.</summary>
public record AddAssignmentLinkCommand(int Id, int TargetId) : IRequest<int>;

/// <summary>Removes link <paramref name="LinkId"/>, which must touch <paramref name="Id"/>.</summary>
public record RemoveAssignmentLinkCommand(int Id, int LinkId) : IRequest;

public sealed class AddAssignmentLinkCommandValidator : AbstractValidator<AddAssignmentLinkCommand>
{
    public const string SelfLink = "A task can't be related to itself.";

    public AddAssignmentLinkCommandValidator()
        => RuleFor(x => x.TargetId).NotEqual(x => x.Id).WithMessage(SelfLink).OverridePropertyName("targetId");
}

public sealed class AssignmentLinkHandler(
    IUnitOfWork unitOfWork,
    IAssignmentVisibilityResolver visibility,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext)
    : IRequestHandler<AddAssignmentLinkCommand, int>,
      IRequestHandler<RemoveAssignmentLinkCommand>
{
    public const string AlreadyLinked = "These tasks are already related.";

    public async Task<int> Handle(AddAssignmentLinkCommand request, CancellationToken cancellationToken)
    {
        // Both must be there for the caller to see: a task they can't open is no way to learn it exists.
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);
        await visibility.EnsureVisibleAsync(request.TargetId, cancellationToken);

        if (await unitOfWork.AssignmentRepository.LinkExistsAsync(request.Id, request.TargetId, cancellationToken))
            throw new ValidationException([new ValidationFailure("targetId", AlreadyLinked)]);

        var one = await unitOfWork.AssignmentRepository.GetByIdAsync(request.Id);
        var other = await unitOfWork.AssignmentRepository.GetByIdAsync(request.TargetId);

        var link = AssignmentLink.Create(one.Id, other.Id, currentUser.GetActor(), DateTime.UtcNow);
        unitOfWork.AssignmentRepository.AddLink(link);
        auditContext.Raise(new AssignmentLinked(one.Id, other.Id, other.Code, other.Name));
        auditContext.Raise(new AssignmentLinked(other.Id, one.Id, one.Code, one.Name));
        await unitOfWork.SaveChangesAsync();

        return link.Id;
    }

    public async Task Handle(RemoveAssignmentLinkCommand request, CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);
        var link = await LinkOfAsync(unitOfWork, request.Id, request.LinkId, cancellationToken);

        var one = await unitOfWork.AssignmentRepository.GetByIdAsync(request.Id);
        var other = await unitOfWork.AssignmentRepository.GetByIdAsync(link.OtherThan(request.Id));

        unitOfWork.AssignmentRepository.RemoveLink(link);
        auditContext.Raise(new AssignmentUnlinked(one.Id, other.Id, other.Code, other.Name));
        auditContext.Raise(new AssignmentUnlinked(other.Id, one.Id, one.Code, one.Name));
        await unitOfWork.SaveChangesAsync();
    }

    /// <summary>The link, when it touches the task; a 404 otherwise, as for a link that is gone.</summary>
    internal static async Task<AssignmentLink> LinkOfAsync(IUnitOfWork unitOfWork, int assignmentId, int linkId, CancellationToken ct)
    {
        var link = await unitOfWork.AssignmentRepository.GetLinkAsync(linkId, ct);
        return link is not null && (link.AssignmentAId == assignmentId || link.AssignmentBId == assignmentId)
            ? link
            : throw new KeyNotFoundException($"Link {linkId} of assignment {assignmentId} was not found.");
    }
}
