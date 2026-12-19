using System.ComponentModel.DataAnnotations.Schema;

namespace Relay.Core.Common;

[NotMapped]
public class PagedResult<T>
{
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public List<T> Items { get; init; } = [];
}
