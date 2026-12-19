namespace Relay.Core.Domain.Entities;

public class WopiLock
{
    public int AttachmentId { get; set; }
    public string LockId { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
