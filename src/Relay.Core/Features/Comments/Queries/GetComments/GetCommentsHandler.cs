using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Comments.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Common;
using Relay.Core.Features.Comments.Contracts;

namespace Relay.Core.Features.Comments.Queries.GetComments;

public class GetCommentsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IAssignmentVisibilityResolver visibility) : IRequestHandler<GetCommentsQuery, IReadOnlyList<CommentResponse>>
{
    public async Task<IReadOnlyList<CommentResponse>> Handle(GetCommentsQuery request, CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.AssignmentId, cancellationToken);

        var comments = await unitOfWork.CommentsRepository.GetCommentsByAssignmentIdAsync(request.AssignmentId);

        var bos = await MapCommentsToCommentsBo(comments);

        return bos.Select(bo => new CommentResponse
        {
            Id = bo.Id,
            AssignmentId = bo.AssignmentId,
            Text = bo.Text,
            DateCreated = bo.DateCreated,
            Author = new CommentPersonResponse
            {
                DisplayName = bo.Author.DisplayName,
                GUID = bo.Author.Guid,
                Username = bo.Author.Username,
                Email = bo.Author.Email
            }
        }).ToList();
    }

    public async Task<IEnumerable<CommentBo>> MapCommentsToCommentsBo(IEnumerable<Comment> comments)
    {
        List<CommentBo> commentsBo = [];

        foreach (var item in comments)
        {
            var authorAd = await directory.GetPersonAsync(item.AuthorGuid);

            var authorBo = MapAdUserToPersonBo(authorAd);

            var commentBo = new CommentBo
            {
                Id = item.Id,
                DateCreated = item.DateCreated,
                AssignmentId = item.AssignmentId,
                Author = authorBo,
                Text = item.Text
            };

            commentsBo.Add(commentBo);
        }

        return commentsBo;
    }

    public PersonDto MapAdUserToPersonBo(DirectoryPerson activeDirectoryUser)
    {
        var cn = activeDirectoryUser.DisplayName;
        var personBo = new PersonDto
        {
            DisplayName = cn,
            Guid = activeDirectoryUser.Guid,
            Username = activeDirectoryUser.Username,
            Email = activeDirectoryUser.Email
        };

        return personBo;
    }
}
