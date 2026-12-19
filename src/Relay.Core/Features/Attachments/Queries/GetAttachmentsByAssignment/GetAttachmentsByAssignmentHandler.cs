using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Logging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Attachments.Contracts;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentsByAssignment;

public class GetAttachmentsByAssignmentHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IWopiEditorUrlResolver editorUrlResolver,
    ILogger<GetAttachmentsByAssignmentHandler> logger)
    : IRequestHandler<GetAttachmentsByAssignmentQuery, IReadOnlyList<AttachmentResponse>>
{
    public async Task<IReadOnlyList<AttachmentResponse>> Handle(
        GetAttachmentsByAssignmentQuery request,
        CancellationToken cancellationToken)
    {
        var attachments = await unitOfWork.AttachmentsRepository.GetAttachmentsByAssignmentAsync(request.AssignmentId);

        var attachmentBos = await Task.WhenAll(attachments.Select(MapAttachmentBoAsync));
        var viewModes = await ViewModesAsync(attachmentBos.Select(bo => bo.SafeFileName), cancellationToken);

        return attachmentBos.Select(bo => new AttachmentResponse
        {
            Id = bo.Id,
            SafeFileName = bo.SafeFileName,
            IsHidden = bo.IsHidden,
            ContentType = bo.ContentType,
            DateInserted = bo.DateInserted,
            DateModified = bo.DateModified,
            AssignmentId = bo.AssignmentId,
            Note = bo.Note,
            AuthorGuid = bo.Author.Guid,
            AuthorCommonName = bo.Author.DisplayName,
            AssignmentCode = bo.Assignment.Code,
            ViewMode = viewModes[Path.GetExtension(bo.SafeFileName)]
        }).ToList();
    }

    /// <summary>
    /// The eye per extension. Collabora's discovery is cached; when Collabora cannot be reached the
    /// list still loads, and Office files keep their eye (the viewer then explains the outage).
    /// </summary>
    private async Task<Dictionary<string, string?>> ViewModesAsync(IEnumerable<string> fileNames, CancellationToken ct)
    {
        var modes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in fileNames)
        {
            var extension = Path.GetExtension(name);
            if (modes.ContainsKey(extension))
                continue;

            if (AttachmentViewPolicy.IsNativeViewable(name))
            {
                modes[extension] = AttachmentViewPolicy.Native;
                continue;
            }

            string? collabora;
            try
            {
                collabora = await editorUrlResolver.GetViewUrlAsync(extension, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                logger.LogWarning(ex, "Collabora discovery unavailable; viewable types fall back to Office files");
                collabora = AttachmentInlineEditPolicy.IsOfficeFamily(name) ? "fallback" : null;
            }

            modes[extension] = collabora is null ? null : AttachmentViewPolicy.Collabora;
        }

        return modes;
    }

    private async Task<AttachmentBo> MapAttachmentBoAsync(Domain.Entities.Attachment attachment)
    {
        var personAd = await directory.GetPersonAsync(attachment.AuthorGuid);

        return new AttachmentBo
        {
            Id = attachment.Id,
            AssignmentId = attachment.AssignmentId,
            Author = personsMapper.ToPersonDto(personAd),
            Note = attachment.Note,
            DateInserted = attachment.DateInserted,
            DateModified = attachment.DateModified,
            SafeFileName = attachment.Name,
            IsHidden = attachment.IsHidden,
            ContentType = attachment.ContentType
        };
    }
}
