using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;
using VisitorManagement.Application.Interfaces.Services;

namespace VisitorManagement.Infrastructure.Storage;

public sealed class AzureBlobStorageService : IBlobStorageService
{
    private readonly BlobStorageSettings _settings;

    public AzureBlobStorageService(IOptions<BlobStorageSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task<BlobUploadResult> UploadVisitorImageAsync(
        int visitorId,
        Stream content,
        string contentType,
        string fileExtension,
        CancellationToken cancellationToken)
    {
        var container = GetContainer();
        await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobName = $"visitors/{visitorId}/{Guid.NewGuid():N}{fileExtension}";
        var blob = container.GetBlobClient(blobName);
        await blob.UploadAsync(content, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        }, cancellationToken);

        return new BlobUploadResult(blobName, blob.Uri, contentType);
    }

    private BlobContainerClient GetContainer()
    {
        if (string.IsNullOrWhiteSpace(_settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "BlobStorage:ConnectionString is not configured. Set it to UseDevelopmentStorage=true for Azurite or an Azure Storage connection string.");
        }

        if (string.IsNullOrWhiteSpace(_settings.ContainerName) ||
            _settings.ContainerName.Length is < 3 or > 63 ||
            _settings.ContainerName.Any(c => !(char.IsLower(c) || char.IsDigit(c) || c == '-')))
        {
            throw new InvalidOperationException("BlobStorage:ContainerName must be a valid lowercase Azure blob container name.");
        }

        return new BlobContainerClient(_settings.ConnectionString, _settings.ContainerName);
    }
}
