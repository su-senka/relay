using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Imaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Profile.Contracts.Commands.SetProfilePhoto;

namespace Relay.Core.Features.Profile.Commands.SetProfilePhoto;

public class SetProfilePhotoHandler(
    IUnitOfWork unitOfWork,
    IImageProcessor imageProcessor,
    IOptions<ProfilePhotoOptions> options)
    : IRequestHandler<SetProfilePhotoCommand, SetProfilePhotoResponse>
{
    public async Task<SetProfilePhotoResponse> Handle(SetProfilePhotoCommand request, CancellationToken cancellationToken)
    {
        var opts = options.Value;

        var normalized = imageProcessor.NormalizeToSquareJpeg(request.RawImage, opts.EdgePixels, opts.JpegQuality, opts.MinEdgePixels);

        var version = await unitOfWork.ProfilePhotoRepository
            .UpsertAsync(request.PersonGuid, normalized, "image/jpeg", cancellationToken);

        return new SetProfilePhotoResponse { Version = version };
    }
}
