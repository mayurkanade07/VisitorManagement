namespace VisitorManagement.Infrastructure.Storage;

public sealed class BlobStorageSettings
{
    public const string SectionName = "BlobStorage";

    public string ConnectionString { get; set; } = string.Empty;
    public string ContainerName { get; set; } = "visitor-images";
}
