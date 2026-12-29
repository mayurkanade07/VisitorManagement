namespace VisitorManagement.Application.Interfaces.Services;

public interface IBlobStorageService
{
    Task<BlobUploadResult> UploadVisitorImageAsync(
        int visitorId,
        Stream content,
        string contentType,
        string fileExtension,
        CancellationToken cancellationToken);
}

public record BlobUploadResult(string BlobName, Uri BlobUri, string ContentType);
