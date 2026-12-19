using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Contracts;
using Relay.Core.Features.Persons.Contracts.Queries.GetPersonByGuid;

namespace Relay.Core.Features.Persons.Queries.GetPersonByGuid;

public class GetPersonByGuidQuery(string guid) : IRequest<GetPersonByGuidResponse>
{
    public string Guid { get; } = guid;
}

public class GetPersonByGuidHandler(IPeopleDirectory directory, IPersonsMapper personsMapper) : IRequestHandler<GetPersonByGuidQuery, GetPersonByGuidResponse>
{
    public async Task<GetPersonByGuidResponse> Handle(GetPersonByGuidQuery request, CancellationToken cancellationToken)
    {
        var userAd = await directory.GetPersonAsync(new Guid(request.Guid));
        var personBo = personsMapper.ToPersonDto(userAd);

        var response = personBo != null
            ? new PersonResponse
            {
                Guid = personBo.Guid,
                DisplayName = personBo.DisplayName,
                Username = personBo.Username,
                Email = personBo.Email
            }
            : null;

        return new GetPersonByGuidResponse { Person = response };
    }
}
