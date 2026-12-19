using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Persons.Commands.StorePersonGuid;

public class StorePersonGuidCommand(string guid) : IRequest, ISelfAuthorizedCommand
{
    public string Guid { get; } = guid;
}

public class StorePersonGuidHandler(IUnitOfWork unitOfWork) : IRequestHandler<StorePersonGuidCommand>
{
    public async Task Handle(StorePersonGuidCommand request, CancellationToken cancellationToken)
    {
        await unitOfWork.PeopleRepository.TryCreateAsync(request.Guid);
    }
}
