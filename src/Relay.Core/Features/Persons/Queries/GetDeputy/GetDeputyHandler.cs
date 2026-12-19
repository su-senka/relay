using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Persons.Contracts;
using Relay.Core.Features.Persons.Contracts.Queries.GetDeputy;

namespace Relay.Core.Features.Persons.Queries.GetDeputy;

public class GetDeputyQuery(Guid userGuid) : IRequest<GetDeputyResponse>
{
    public Guid UserGuid { get; } = userGuid;
}

public class GetDeputyHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IPersonsMapper personsMapper) : IRequestHandler<GetDeputyQuery, GetDeputyResponse>
{
    public async Task<GetDeputyResponse> Handle(GetDeputyQuery request, CancellationToken cancellationToken)
    {
        // Someone without a People row (not signed in yet, or not in Relay's data) has no
        // deputy: 204, not the 500 the throwing GetByGuidAsync gave.
        var person = await unitOfWork.PeopleRepository.FindByGuidAsync(request.UserGuid);

        PersonDto? deputyBo = null;

        if (person?.DeputyGuid != null)
        {
            var directoryPerson = await directory.GetPersonAsync((Guid)person.DeputyGuid);
            deputyBo = personsMapper.ToPersonDto(directoryPerson);
        }

        var deputy = deputyBo != null
            ? new PersonResponse
            {
                Guid = deputyBo.Guid,
                DisplayName = deputyBo.DisplayName,
                Username = deputyBo.Username,
                Email = deputyBo.Email
            }
            : null;

        return new GetDeputyResponse { Deputy = deputy };
    }
}
