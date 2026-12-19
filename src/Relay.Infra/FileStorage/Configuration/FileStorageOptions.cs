namespace Relay.Infra.FileStorage.Configuration;

public class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string Root { get; set; } = "./data/files";

    public int MinimumFreeSpaceGb { get; set; } = 5;
}
