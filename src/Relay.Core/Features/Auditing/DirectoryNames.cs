using Microsoft.Extensions.Caching.Memory;
using Relay.Core.Contracts.People;
using Relay.Core.Features.Persons.Contracts;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Core.Features.Auditing;

/// <summary>People's names from the directory for history and activity lines, cached a while.</summary>
public static class DirectoryNames
{
    public static async Task<Dictionary<Guid, PersonResponse>> ResolveAsync(
        IEnumerable<Guid> people, IPeopleDirectory directory, IPersonsMapper personsMapper, IMemoryCache cache)
    {
        var guids = people.ToHashSet();
        var resolved = new Dictionary<Guid, PersonResponse>(guids.Count);

        foreach (var guid in guids)
        {
            resolved[guid] = (await cache.GetOrCreateAsync($"history-actor:{guid}", async cacheEntry =>
            {
                var directoryPerson = await directory.GetPersonAsync(guid);

                var isPlaceholder = directoryPerson.Email == "Not Found";
                cacheEntry.AbsoluteExpirationRelativeToNow =
                    isPlaceholder ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(15);

                if (isPlaceholder)
                {
                    return new PersonResponse
                    {
                        Guid = guid.ToString(),
                        DisplayName = $"Unknown user ({guid.ToString()[..8]})",
                    };
                }

                var dto = personsMapper.ToPersonDto(directoryPerson);
                return new PersonResponse
                {
                    Guid = dto.Guid,
                    DisplayName = dto.DisplayName,
                    Username = dto.Username,
                    Email = dto.Email,
                };
            }))!;
        }

        return resolved;
    }
}
