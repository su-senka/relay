namespace Relay.Core.Features.Reservations.Exceptions;

/// <summary>The number already belongs to a live task or to another reservation of the department and year.</summary>
public sealed class ReservedNumberTakenException(int number, int year)
    : InvalidOperationException($"Number {number}/{year} is already taken.");
