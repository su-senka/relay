using DocumentFormat.OpenXml.Office2010.Excel;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Comments.Commands.RemoveComment;

public class RemoveCommentHandler(IUnitOfWork unitOfWork) : IRequestHandler<RemoveCommentCommand, Nothing>
{
    public async Task<Nothing> Handle(RemoveCommentCommand request, CancellationToken cancellationToken)
    {
        await unitOfWork.CommentsRepository.RemoveAsync(request.CommentId);

        return Nothing.Value;
    }
}
