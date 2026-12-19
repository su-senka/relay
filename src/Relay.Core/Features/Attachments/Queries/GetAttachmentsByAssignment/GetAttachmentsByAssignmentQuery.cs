using Relay.Core.Common.Messaging;
using Relay.Core.Features.Attachments.Contracts;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentsByAssignment;

public record GetAttachmentsByAssignmentQuery(int AssignmentId) : IRequest<IReadOnlyList<AttachmentResponse>>;
