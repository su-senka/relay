using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Attachments.Queries.CheckAttachmentExists;

public record CheckAttachmentExistsQuery(int AssignmentId, string Name) : IRequest<bool>;
