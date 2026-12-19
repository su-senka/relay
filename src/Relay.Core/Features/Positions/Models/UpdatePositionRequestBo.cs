namespace Relay.Core.Features.Positions.Models;

public class UpdatePositionRequestBo
{
    public int Id { get; set; }
    public string Abbreviation { get; set; } = string.Empty;
    public string PositionName { get; set; } = string.Empty;
    public string ManagerGuid { get; set; } = string.Empty;
}
