using Relay.Core.Domain.Entities;
using Relay.Core.Features.Comments.Models;

namespace Relay.Core.Features.Comments.Mapping;

public interface ICommentsMapper
{
    Comment MapCreateCommentBoToComment(CreateCommentBo commentBo);
}
