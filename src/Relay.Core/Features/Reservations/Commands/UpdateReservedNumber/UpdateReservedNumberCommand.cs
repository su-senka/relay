using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Exceptions;

namespace Relay.Core.Features.Reservations.Commands.UpdateReservedNumber;

/// <summary>
/// Hands a free reservation to someone else or rewrites its note. The number
/// and year stay: to change those, cancel it and reserve again. A used one is read-only.
/// </summary>
public record UpdateReservedNumberCommand(Guid Guid, string OwnerGuid, string? Note) : IRequest;

public record UpdateReservedNumberRequest(string OwnerGuid, string? Note);

public class UpdateReservedNumberCommandValidator : AbstractValidator<UpdateReservedNumberCommand>
{
    public UpdateReservedNumberCommandValidator()
    {
        RuleFor(x => x.Guid).NotEmpty().WithMessage("Guid is required");
        RuleFor(x => x.OwnerGuid).NotEmpty().Must(g => Guid.TryParse(g, out _)).WithMessage("OwnerGuid must be a GUID");
        RuleFor(x => x.Note).MaximumLength(2000).WithMessage("Note must not exceed 2000 characters");
    }
}

public class UpdateReservedNumberHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateReservedNumberCommand>
{
    public async Task Handle(UpdateReservedNumberCommand request, CancellationToken cancellationToken)
    {
        // Tracked: the authorizer loaded the same row, and a second, untracked copy could not be saved.
        var reservation = await unitOfWork.ReservationsRepository.GetReservationByGuidAsync(request.Guid);
        if (reservation.AssignmentId is not null)
            throw new ReservationUsedException(request.Guid);

        await unitOfWork.PeopleRepository.TryCreateAsync(request.OwnerGuid);
        reservation.OwnerId = Guid.Parse(request.OwnerGuid);
        reservation.Note = request.Note?.Trim() ?? string.Empty;
        await unitOfWork.ReservationsRepository.UpdateMultipleReservedNumbersAsync([reservation]);
    }
}
