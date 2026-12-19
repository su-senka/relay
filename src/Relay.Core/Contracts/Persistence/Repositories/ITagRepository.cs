using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface ITagRepository
{
    Task<List<Tag>> GetAllTagsAsync();
    Task<List<Tag>> GetTagsByNameAsync(string value);
    Task<List<Tag>> GetTagsByNamesAsync(List<string> names);
}
