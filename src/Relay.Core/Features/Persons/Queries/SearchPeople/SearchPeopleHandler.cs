using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Contracts;
using Relay.Core.Features.Persons.Contracts.Queries.SearchPeople;

namespace Relay.Core.Features.Persons.Queries.SearchPeople;

public class SearchPeopleQuery(string searchString, int maxResults, int primaryLocality)
    : IRequest<SearchPeopleResponse>
{
    public string SearchString { get; } = searchString;
    public int MaxResults { get; } = maxResults;
    public int PrimaryLocality { get; } = primaryLocality;
}

public class SearchPeopleHandler(IPeopleDirectory directory, IPersonsMapper personsMapper)
    : IRequestHandler<SearchPeopleQuery, SearchPeopleResponse>
{
    public async Task<SearchPeopleResponse> Handle(SearchPeopleQuery request, CancellationToken cancellationToken)
    {
        var users = await directory.SearchAsync(request.SearchString, request.MaxResults, request.PrimaryLocality);

        var peopleBo = users.Select(personsMapper.ToPersonDto);
        var peopleBos = peopleBo.OrderBy(x => !x.DisplayName.Contains(request.PrimaryLocality.ToString())).ThenBy(x => x.DisplayName);

        var people = peopleBos.Select(bo => new PersonResponse
        {
            Guid = bo.Guid,
            DisplayName = bo.DisplayName,
            Username = bo.Username,
            Email = bo.Email
        }).ToList();

        return new SearchPeopleResponse { People = people };
    }
}
