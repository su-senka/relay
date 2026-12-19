using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Contracts.Queries.CheckPersonExists;

namespace Relay.Core.Features.Persons.Queries.CheckPersonExists;

public class CheckPersonExistsQuery(string guid) : IRequest<CheckPersonExistsResponse>
{
    public string Guid { get; } = guid;
}

public class CheckPersonExistsHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CheckPersonExistsQuery, CheckPersonExistsResponse>
{
    public async Task<CheckPersonExistsResponse> Handle(CheckPersonExistsQuery request, CancellationToken cancellationToken)
    {
        var exists = await unitOfWork.PeopleRepository.ExistsByGuidAsync(request.Guid);

        return new CheckPersonExistsResponse { Exists = exists };
    }
}
