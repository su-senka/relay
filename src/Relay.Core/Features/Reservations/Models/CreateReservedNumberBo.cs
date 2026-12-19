namespace Relay.Core.Features.Reservations.Models;

public class CreateReservedNumberBo
{
    public short Number { get; set; }

    public int DepartmentId { get; set; }

    public int? AssignmentId { get; set; }

    public string OwnerId { get; set; } = string.Empty;

    public string Note { get; set; } = string.Empty;

    public int Year { get; set; }
}
