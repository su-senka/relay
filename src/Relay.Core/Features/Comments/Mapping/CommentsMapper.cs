using Relay.Core.Domain.Entities;
using Relay.Core.Features.Comments.Models;

namespace Relay.Core.Features.Comments.Mapping;

public class CommentsMapper : ICommentsMapper
{
    public Comment MapCreateCommentBoToComment(CreateCommentBo commentBo)
    {
        var comment = new Comment
        {
            DateCreated = DateTime.Now,
            AuthorGuid = new Guid(commentBo.AuthorGuid),
            Text = commentBo.Text
        };

        return comment;
    }
}
