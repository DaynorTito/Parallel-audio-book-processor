namespace AudioProcessorServer.Services;

public interface IObjectStorageService
{
    Task<string> UploadFileAsync(string filePath, string objectName);
    Task<Stream> DownloadFileAsync(string objectName);
    Task<bool> DeleteFileAsync(string objectName);
    Task EnsureBucketExistsAsync();

    /// <summary>
    /// Returns object metadata (content length, content type) without downloading the body.
    /// Used to populate Content-Length and Accept-Ranges headers before streaming.
    /// </summary>
    Task<ObjectMetadata> GetObjectMetadataAsync(string objectName);

    /// <summary>
    /// Streams a byte range from object storage directly to the caller.
    /// When offset and length are null the entire object is streamed.
    /// Passing explicit values causes a targeted ranged GET against MinIO,
    /// so only the requested bytes are transferred over the network.
    /// </summary>
    Task<Stream> StreamObjectRangeAsync(string objectName, long? offset = null, long? length = null);
}

public class ObjectMetadata
{
    public long ContentLength { get; init; }
    public string ContentType { get; init; } = string.Empty;
    public string ObjectName { get; init; } = string.Empty;
}
