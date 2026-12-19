using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface ICommentsRepo
{
    Task<IEnumerable<Comment>> GetCommentsByAssignmentIdAsync(int id);
    Task<Comment> GetByIdWithAssignmentAsync(int id);
    Task AddAsync(Comment comment);
    Task RemoveAsync(int id);
}
