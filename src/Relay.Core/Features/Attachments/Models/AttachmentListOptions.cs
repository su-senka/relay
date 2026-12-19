using System.Text.Json;
using System.Text.Json.Serialization;

namespace Relay.Core.Features.Attachments.Models;

/// <summary>Which attachments Admin → Attachments lists. Deleted ones stay in the table, hidden.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AttachmentStateFilter>))]
public enum AttachmentStateFilter
{
    Active,
    Deleted,
    All
}

[JsonConverter(typeof(JsonStringEnumConverter<AttachmentSort>))]
public enum AttachmentSort
{
    DateInsertedDesc,
    DateInsertedAsc,
    NameAsc,
    SizeDesc
}
