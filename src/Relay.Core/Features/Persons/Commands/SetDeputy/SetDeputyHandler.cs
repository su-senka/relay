using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.Persons.Commands.SetDeputy;

public class SetDeputyCommand(Guid delegatorGuid, PersonResponse? newDeputy) : IRequest, ISelfAuthorizedCommand
{
    public Guid DelegatorGuid { get; } = delegatorGuid;
    public PersonResponse? NewDeputy { get; } = newDeputy;
}

public class SetDeputyHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetDeputyCommand>
{
    public async Task Handle(SetDeputyCommand request, CancellationToken cancellationToken)
    {
        var dto = new SetDeputyDto
        {
            DelegatorGuid = request.DelegatorGuid,
            NewDeputy = request.NewDeputy != null
                ? new PersonDto
                {
                    Guid = request.NewDeputy.Guid,
                    DisplayName = request.NewDeputy.DisplayName,
                    Username = request.NewDeputy.Username,
                    Email = request.NewDeputy.Email
                }
                : null
        };

        var delegator = await unitOfWork.PeopleRepository.GetByGuidAsync(dto.DelegatorGuid);

        if (dto.NewDeputy == null)
        {
            delegator.DeputyGuid = null;
        }
        else
        {
            await StorePersonGuidAsync(dto.NewDeputy.Guid);
            var deputy = await unitOfWork.PeopleRepository.GetByGuidAsync(new Guid(dto.NewDeputy.Guid));
            delegator.Deputy = deputy;
        }

        await unitOfWork.PeopleRepository.UpdateAsync(delegator);
    }

    public async Task StorePersonGuidAsync(string guid)
    {
        await unitOfWork.PeopleRepository.TryCreateAsync(guid);
    }
}
