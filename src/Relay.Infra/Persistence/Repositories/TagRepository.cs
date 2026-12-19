using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class TagRepository(RelayContext context) : ITagRepository
{
    public async Task<List<Tag>> GetAllTagsAsync()
    {
        return await context.Tags.ToListAsync();
    }

    public async Task<List<Tag>> GetTagsByNameAsync(string value)
    {
        return await context.Tags.Where(tag => tag.Name.Contains(value)).ToListAsync();
    }

    public async Task<List<Tag>> GetTagsByNamesAsync(List<string> names)
    {
        return await context.Tags.Where(t => names.Contains(t.Name)).ToListAsync();
    }
}
