using AudioProcessorServer.Data;
using Microsoft.EntityFrameworkCore;

namespace AudioProcessorServer.Services;

public class AudioStorageService : IAudioStorageService
{
    private readonly AudioDbContext _context;
    private readonly IAudioProcessingOrchestrator _processingOrchestrator;
    private readonly IObjectStorageService _objectStorageService;
    private readonly string _fileStorePath;
    private readonly ILogger<AudioStorageService> _logger;

    private static readonly string[] AllowedContentTypes =
    {
        "audio/mpeg",
        "audio/wav",
        "audio/wave",
        "audio/x-wav"
    };

    private const long MaxFileSizeBytes = 50 * 1024 * 1024;

    public AudioStorageService(
        AudioDbContext context,
        IAudioProcessingOrchestrator processingOrchestrator,
        IObjectStorageService objectStorageService,
        IWebHostEnvironment environment,
        ILogger<AudioStorageService> logger)
    {
        _context = context;
        _processingOrchestrator = processingOrchestrator;
        _objectStorageService = objectStorageService;
        _logger = logger;
        _fileStorePath = Path.Combine(environment.ContentRootPath, "FileStore");

        if (!Directory.Exists(_fileStorePath))
        {
            Directory.CreateDirectory(_fileStorePath);
        }
    }

    public async Task<AudioFile> SaveAudioFileAsync(IFormFile audioFile)
    {
        ValidateAudioFile(audioFile);

        var tempFilePath = await SaveTemporaryFileAsync(audioFile);

        try
        {
            var processingResult = await _processingOrchestrator.ProcessAudioFileAsync(
                tempFilePath,
                audioFile.FileName);

            var audioFileRecord = await CreateDatabaseRecordAsync(audioFile.FileName, processingResult);

            CleanupFiles(tempFilePath);

            _logger.LogInformation("Audio file saved successfully with ID: {FileId}", audioFileRecord.Id);

            return audioFileRecord;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving audio file");
            CleanupFiles(tempFilePath);
            throw;
        }
    }

    public async Task<AudioFile?> GetAudioFileAsync(Guid id)
    {
        return await _context.AudioFiles.FindAsync(id);
    }

    public async Task<List<AudioFile>> GetAllAudioFilesAsync()
    {
        return await _context.AudioFiles
            .OrderByDescending(a => a.UploadedAt)
            .ToListAsync();
    }

    public async Task<bool> DeleteAudioFileAsync(Guid id)
    {
        var audioFile = await _context.AudioFiles.FindAsync(id);
        if (audioFile == null)
        {
            return false;
        }

        try
        {
            await _objectStorageService.DeleteFileAsync(audioFile.ObjectName);

            _context.AudioFiles.Remove(audioFile);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Audio file deleted successfully: {FileId}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting audio file: {FileId}", id);
            throw;
        }
    }

    public async Task<(byte[] fileBytes, string contentType, string fileName)?> GetAudioFileBytesAsync(Guid id)
    {
        var audioFile = await _context.AudioFiles.FindAsync(id);
        if (audioFile == null)
        {
            return null;
        }

        try
        {
            using var stream = await _objectStorageService.DownloadFileAsync(audioFile.ObjectName);
            using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream);

            return (memoryStream.ToArray(), audioFile.ContentType, audioFile.OriginalFileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading file from object storage: {FileId}", id);
            return null;
        }
    }
    
    private static void ValidateAudioFile(IFormFile audioFile)
    {
        if (audioFile == null || audioFile.Length == 0)
        {
            throw new ArgumentException("Audio file cannot be empty");
        }

        if (audioFile.Length > MaxFileSizeBytes)
        {
            throw new ArgumentException(
                $"File size exceeds maximum allowed size of {MaxFileSizeBytes / 1024 / 1024} MB");
        }

        if (!AllowedContentTypes.Contains(audioFile.ContentType.ToLower()))
        {
            throw new ArgumentException(
                $"File type not allowed. Accepted types: {string.Join(", ", AllowedContentTypes)}");
        }
    }

    private async Task<string> SaveTemporaryFileAsync(IFormFile audioFile)
    {
        var fileExtension = Path.GetExtension(audioFile.FileName);
        var tempFileName =
            $"temp_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}{fileExtension}";
        var tempFilePath = Path.Combine(_fileStorePath, tempFileName);

        using var stream = new FileStream(tempFilePath, FileMode.Create);
        await audioFile.CopyToAsync(stream);

        return tempFilePath;
    }

    private async Task<AudioFile> CreateDatabaseRecordAsync(
        string originalFileName,
        ProcessingResult processingResult)
    {
        var audioFileRecord = new AudioFile
        {
            Id = Guid.NewGuid(),
            FileName = processingResult.ObjectName,
            OriginalFileName = originalFileName,
            ObjectName = processingResult.ObjectName,
            FileSizeBytes = processingResult.CompressedSizeBytes,
            ContentType = "audio/mp4",
            UploadedAt = DateTime.UtcNow,
            OriginalSizeBytes = processingResult.OriginalSizeBytes,
            CompressionTimeMs = processingResult.CompressionTimeMs,
            CompressionRatio = processingResult.CompressionRatio,
            Transcription = processingResult.FullTranscription,
            Summary = processingResult.Summary,
            TranscriptionTimeMs = processingResult.TranscriptionTimeMs,
            TotalProcessingTimeMs = processingResult.TotalProcessingTimeMs
        };

        _context.AudioFiles.Add(audioFileRecord);
        await _context.SaveChangesAsync();

        return audioFileRecord;
    }

    private void CleanupFiles(params string[] filePaths)
    {
        foreach (var filePath in filePaths)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to delete temporary file: {FilePath}", filePath);
            }
        }
    }
}
