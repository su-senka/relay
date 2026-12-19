using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Domain.Enums;

public enum AssignmentState
{
    [Display(Name = "Ongoing")]
    Ongoing,
    [Display(Name = "Completed")]
    Completed,
    [Display(Name = "Cancelled")]
    Canceled,

    [Display(Name = "In review")]
    InReview = 3,
    [Display(Name = "Overdue")]
    Overdue = 4,
}
