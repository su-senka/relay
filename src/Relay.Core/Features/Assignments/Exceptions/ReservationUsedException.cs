namespace Relay.Core.Features.Assignments.Exceptions;

/// <summary>A reservation a task already took can't be changed.</summary>
public sealed class ReservationUsedException(Guid reservationId)
    : InvalidOperationException($"Reservation {reservationId} is used by a task and cannot be changed.");
