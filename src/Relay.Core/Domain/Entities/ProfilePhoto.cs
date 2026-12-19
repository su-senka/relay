namespace Relay.Core.Domain.Entities;

public class ProfilePhoto
{
    public Guid PersonGuid { get; set; }

    public byte[] Bytes { get; set; } = [];

    public string ContentType { get; set; } = "image/jpeg";

    public int Version { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
