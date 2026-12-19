using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Exceptions;

namespace Relay.Core.Features.Positions.Commands.DeletePosition;

public record DeletePositionCommand(int Id) : IRequest;

public class DeletePositionCommandValidator : AbstractValidator<DeletePositionCommand>
{
    public DeletePositionCommandValidator() => RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id must be greater than 0");
}

public class DeletePositionHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeletePositionCommand>
{
    public async Task Handle(DeletePositionCommand request, CancellationToken cancellationToken)
    {
        var function = await unitOfWork.PositionsRepository.GetByIdWithIncludesAsync(request.Id);
        if (await unitOfWork.PositionsRepository.AnyAssignmentsAsync(request.Id))
            throw new LookupInUseException($"Manager function {request.Id} is used by tasks and cannot be deleted.");

        await unitOfWork.PositionsRepository.DeleteAsync(function);
    }
}
