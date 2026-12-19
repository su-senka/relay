using System.Globalization;
using Relay.Core.Extensions;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Notifications;

/// <summary>Wording for audit field changes in mails; mirrors the web's historyLabels.ts.</summary>
public static class EmailChangeLabels
{
    private const string Empty = "–";

    private static readonly Dictionary<string, string> FieldLabels = new()
    {
        [AuditFieldKeys.Name] = "Name",
        [AuditFieldKeys.Description] = "Description",
        [AuditFieldKeys.PercentFinished] = "Progress",
        [AuditFieldKeys.State] = "State",
        [AuditFieldKeys.DateStarted] = "Started",
        [AuditFieldKeys.DateOfExpectedCompletion] = "Deadline",
        [AuditFieldKeys.Category] = "Category",
        [AuditFieldKeys.Owner] = "Responsible",
        [AuditFieldKeys.Responsible] = "Responsible",
        [AuditFieldKeys.Tags] = "Tags",
        [AuditFieldKeys.Section] = "Section",
        [AuditFieldKeys.Department] = "Department",
        ["Solver"] = "Solver",
        ["Coworking"] = "Coworker",
        ["Informed"] = "Informed",
    };

    private static readonly Dictionary<string, string> StateLabels = new()
    {
        ["Ongoing"] = "Ongoing",
        ["Completed"] = "Completed",
        ["Canceled"] = "Canceled",
        ["InReview"] = "In review",
    };

    /// <summary>
    /// The web's wording at every level: one Solver,
    /// the Responsible, and on level 1 the position holder.
    /// </summary>
    public static string Field(string field) => FieldLabels.GetValueOrDefault(field, field);

    public static bool IsPersonField(string field) =>
        field is AuditFieldKeys.Responsible or AuditFieldKeys.Owner or "Solver" or "Coworking" or "Informed";

    public static bool IsRich(string field) => field == AuditFieldKeys.Description;

    public static string Value(string field, string? value, string? label)
    {
        if (!string.IsNullOrWhiteSpace(label))
            return label;
        if (string.IsNullOrWhiteSpace(value))
            return Empty;

        return field switch
        {
            AuditFieldKeys.State => StateLabels.GetValueOrDefault(value, value),
            AuditFieldKeys.PercentFinished => $"{value} %",
            AuditFieldKeys.DateStarted or AuditFieldKeys.DateOfExpectedCompletion
                when DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)
                => date.ToCustomFormat(),
            _ => value,
        };
    }
}
