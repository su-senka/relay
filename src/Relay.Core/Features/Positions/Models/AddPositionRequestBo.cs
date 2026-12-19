namespace Relay.Core.Features.Positions.Models;

public class AddPositionRequestBo
{
    public string Abbreviation { get; set; } = string.Empty;
    public string PositionName { get; set; } = string.Empty;
    public string ManagerGuid { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
}
