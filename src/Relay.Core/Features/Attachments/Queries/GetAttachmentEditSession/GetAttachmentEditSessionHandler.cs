using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Features.Attachments.Exceptions;
using Relay.Core.Features.Attachments;
using Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentEditSession;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentEditSession;

public class GetAttachmentEditSessionHandler(
    IUnitOfWork unitOfWork,
    IWopiTokenService tokenService,
    IWopiEditorUrlResolver editorUrlResolver,
    IOptions<WopiOptions> wopiOptions)
    : IRequestHandler<GetAttachmentEditSessionQuery, GetAttachmentEditSessionResponse>
{
    public async Task<GetAttachmentEditSessionResponse> Handle(GetAttachmentEditSessionQuery request, CancellationToken cancellationToken)
    {
        var attachment = await unitOfWork.AttachmentsRepository.GetByIdAsync(request.AttachmentId);

        if (attachment.IsHidden)
            throw new InvalidOperationException($"Attachment {request.AttachmentId} is hidden and cannot be opened.");

        if (!AttachmentInlineEditPolicy.IsInlineEditable(attachment.Name))
            throw new UnsupportedAttachmentInlineEditException(AttachmentInlineEditPolicy.UnsupportedInlineEditMessage);

        var extension = Path.GetExtension(attachment.Name);

        string? editorUrl;
        try
        {
            editorUrl = await editorUrlResolver.GetEditUrlAsync(extension, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            throw new InlineEditorUnavailableException("The online editor is unavailable right now. Please try again later.", ex);
        }

        if (string.IsNullOrEmpty(editorUrl))
            throw new UnsupportedAttachmentInlineEditException(AttachmentInlineEditPolicy.UnsupportedInlineEditMessage);

        var options = wopiOptions.Value;
        if (string.IsNullOrWhiteSpace(options.HostBaseUrl))
            throw new InlineEditorUnavailableException("Wopi:HostBaseUrl is not configured.");
        if (string.IsNullOrWhiteSpace(options.TokenSecret))
            throw new InlineEditorUnavailableException("Online editing is not configured in this environment.");

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(options.TokenLifetimeMinutes);
        var accessToken = tokenService.IssueToken(new WopiTokenPayload
        {
            AttachmentId = attachment.Id,
            UserGuid = request.UserGuid,
            UserName = request.UserName,
            CanWrite = request.CanWrite,
            ExpiresAt = expiresAt
        });

        var wopiSrc = $"{options.HostBaseUrl.TrimEnd('/')}/wopi/files/{attachment.Id}";
        var separator = editorUrl.EndsWith('?') || editorUrl.EndsWith('&')
            ? string.Empty
            : editorUrl.Contains('?') ? "&" : "?";

        return new GetAttachmentEditSessionResponse
        {
            ActionUrl = $"{editorUrl}{separator}WOPISrc={Uri.EscapeDataString(wopiSrc)}",
            AccessToken = accessToken,
            AccessTokenTtl = expiresAt.ToUnixTimeMilliseconds(),
            FileName = attachment.Name
        };
    }
}
