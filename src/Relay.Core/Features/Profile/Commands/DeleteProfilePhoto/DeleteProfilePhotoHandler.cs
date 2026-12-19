using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Profile.Commands.DeleteProfilePhoto;

public class DeleteProfilePhotoHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeleteProfilePhotoCommand, Nothing>
{
    public async Task<Nothing> Handle(DeleteProfilePhotoCommand request, CancellationToken cancellationToken)
    {
        await unitOfWork.ProfilePhotoRepository.DeleteAsync(request.PersonGuid, cancellationToken);
        return Nothing.Value;
    }
}
