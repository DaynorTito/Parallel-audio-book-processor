using Minio;
using Minio.DataModel.Args;

namespace AudioProcessorServer.Services;

public class ObjectStorageService : IObjectStorageService
{
    private readonly IMinioClient _minioClient;
    private readonly string _bucketName;
    private readonly ILogger<ObjectStorageService> _logger;

    public ObjectStorageService(
        IMinioClient minioClient,
        IConfiguration configuration,
        ILogger<ObjectStorageService> logger)
    {
        _minioClient = minioClient;
        _bucketName = configuration["MinIO:BucketName"] ?? "audio-files";
        _logger = logger;
    }

    public async Task EnsureBucketExistsAsync()
    {
        var bucketExistsArgs = new BucketExistsArgs()
            .WithBucket(_bucketName);

        var found = await _minioClient.BucketExistsAsync(bucketExistsArgs);

        if (!found)
        {
            var makeBucketArgs = new MakeBucketArgs()
                .WithBucket(_bucketName);

            await _minioClient.MakeBucketAsync(makeBucketArgs);
            _logger.LogInformation("Created bucket: {BucketName}", _bucketName);
        }
    }

    public async Task<string> UploadFileAsync(string filePath, string objectName)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("File not found for upload", filePath);
        }

        var fileInfo = new FileInfo(filePath);
        var contentType = ResolveContentType(objectName);

        var putObjectArgs = new PutObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectName)
            .WithFileName(filePath)
            .WithContentType(contentType);

        await _minioClient.PutObjectAsync(putObjectArgs);

        _logger.LogInformation(
            "Uploaded file to MinIO: {ObjectName}, Size: {Size} bytes",
            objectName,
            fileInfo.Length);

        return objectName;
    }

    public async Task<Stream> DownloadFileAsync(string objectName)
    {
        var memoryStream = new MemoryStream();

        var getObjectArgs = new GetObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectName)
            .WithCallbackStream(stream => stream.CopyTo(memoryStream));

        await _minioClient.GetObjectAsync(getObjectArgs);
        memoryStream.Position = 0;

        _logger.LogInformation("Downloaded file from MinIO: {ObjectName}", objectName);

        return memoryStream;
    }

    public async Task<bool> DeleteFileAsync(string objectName)
    {
        try
        {
            var removeObjectArgs = new RemoveObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(objectName);

            await _minioClient.RemoveObjectAsync(removeObjectArgs);

            _logger.LogInformation("Deleted file from MinIO: {ObjectName}", objectName);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting file from MinIO: {ObjectName}", objectName);
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<ObjectMetadata> GetObjectMetadataAsync(string objectName)
    {
        long contentLength = 0;
        string contentType = ResolveContentType(objectName);

        // StatObject returns headers including Content-Length without downloading the body.
        var statArgs = new StatObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectName);

        var stat = await _minioClient.StatObjectAsync(statArgs);

        contentLength = stat.Size;

        // Prefer the stored content-type when available.
        if (!string.IsNullOrWhiteSpace(stat.ContentType))
        {
            contentType = stat.ContentType;
        }

        _logger.LogInformation(
            "Fetched metadata for {ObjectName}: {ContentLength} bytes, {ContentType}",
            objectName,
            contentLength,
            contentType);

        return new ObjectMetadata
        {
            ObjectName = objectName,
            ContentLength = contentLength,
            ContentType = contentType
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// When <paramref name="offset"/> and <paramref name="length"/> are provided the method
    /// issues a ranged GET to MinIO so only the requested bytes are transferred over the
    /// internal network.  The returned <see cref="MemoryStream"/> is positioned at zero and
    /// ready to be forwarded directly to the HTTP response.
    ///
    /// ASP.NET Core's <c>FileStreamResult</c> with <c>EnableRangeProcessing = true</c> handles
    /// the 206 Partial Content response, Range / Content-Range headers, and multi-range
    /// requests automatically once this method hands it the correct byte slice.
    /// </remarks>
    public async Task<Stream> StreamObjectRangeAsync(
        string objectName,
        long? offset = null,
        long? length = null)
    {
        var memoryStream = new MemoryStream();

        var getObjectArgs = new GetObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectName)
            .WithCallbackStream(stream => stream.CopyTo(memoryStream));
        
        if (offset.HasValue && length.HasValue)
        {
            getObjectArgs = getObjectArgs.WithOffsetAndLength(offset.Value, length.Value);

            _logger.LogInformation(
                "Ranged GET from MinIO: {ObjectName}, offset={Offset}, length={Length}",
                objectName,
                offset.Value,
                length.Value);
        }
        else
        {
            _logger.LogInformation(
                "Full stream GET from MinIO: {ObjectName}",
                objectName);
        }

        await _minioClient.GetObjectAsync(getObjectArgs);
        memoryStream.Position = 0;

        return memoryStream;
    }
    
    private static string ResolveContentType(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".mp3" => "audio/mpeg",
            ".m4a" => "audio/mp4",
            ".wav" => "audio/wav",
            ".aac" => "audio/aac",
            _ => "application/octet-stream"
        };
    }
}
