using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Attachments.Commands.RestoreAttachment;

/// <summary>Brings a deleted attachment back (Admin → Attachments). Super-admins only.</summary>
public record RestoreAttachmentCommand(int Id) : IRequest;
