using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class CommentsRepository(RelayContext context) : ICommentsRepo
{
    public async Task<IEnumerable<Comment>> GetCommentsByAssignmentIdAsync(int id)
    {
        var query = await context.Comments
            .Where(x => x.AssignmentId == id)
            .OrderByDescending(x => x.DateCreated)
            .ToListAsync();

        return query;
    }

    public async Task AddAsync(Comment sender)
    {
        await context.Comments.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    public async Task<Comment> GetByIdWithAssignmentAsync(int id)
    {
        var comment = await context.Comments
            .Include(x => x.Author)
            .Include(x => x.Assignment)
                .ThenInclude(a => a.AssignmentPeople)
                    .ThenInclude(ap => ap.Person)
            .Include(x => x.Assignment)
                .ThenInclude(a => a.NotificationSettings)
            .SingleAsync(x => x.Id == id);

        return comment;
    }

    public async Task RemoveAsync(int id)
    {
        var comment = await context.Comments.FindAsync(id) ?? throw new Exception($"Comment with id {id} was not found.");

        context.Comments.Remove(comment);
        await context.SaveChangesAsync();
    }
}
