using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Domain.Enums;

public enum PriorityBo
{
    [Display(Name = "Unspecified")]
    None = 0,
    [Display(Name = "Low")]
    Low = 1,
    [Display(Name = "Normal")]
    Normal = 2,
    [Display(Name = "High")]
    High = 3
}
