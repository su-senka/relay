using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Attachments.Queries.CheckAttachmentExists;

public class CheckAttachmentExistsHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CheckAttachmentExistsQuery, bool>
{
    public async Task<bool> Handle(CheckAttachmentExistsQuery request, CancellationToken cancellationToken)
    {
        return await AttachmentExistsAsync(request.AssignmentId, request.Name, cancellationToken);
    }

    public async Task<bool> AttachmentExistsAsync(int assignmentId, string name, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(assignmentId);

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name must not be null or whitespace.", nameof(name));

        return await unitOfWork.AttachmentsRepository.ExistsActiveByNameAsync(assignmentId, name, ct);
    }
}
