using AudioProcessorServer.Data;
using Microsoft.AspNetCore.Mvc;
using AudioProcessorServer.Services;

namespace AudioProcessorServer.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class AudioController : ControllerBase
{
    private readonly IAudioStorageService _audioStorageService;
    private readonly IBackgroundAudioProcessor _backgroundProcessor;
    private readonly IParallelBatchProcessor _batchProcessor;
    private readonly IObjectStorageService _objectStorageService;
    private readonly IAudioFilterService _filterService;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<AudioController> _logger;

    public AudioController(
        IAudioStorageService audioStorageService,
        IBackgroundAudioProcessor backgroundProcessor,
        IParallelBatchProcessor batchProcessor,
        IObjectStorageService objectStorageService,
        IAudioFilterService filterService,
        IWebHostEnvironment environment,
        ILogger<AudioController> logger)
    {
        _audioStorageService = audioStorageService;
        _backgroundProcessor = backgroundProcessor;
        _batchProcessor = batchProcessor;
        _objectStorageService = objectStorageService;
        _filterService = filterService;
        _environment = environment;
        _logger = logger;
    }

    /// <summary>
    /// Upload an audio file for synchronous processing.
    /// </summary>
    [HttpPost("upload")]
    [ProducesResponseType(typeof(AudioFile), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadAudio(IFormFile audioFile)
    {
        try
        {
            var savedFile = await _audioStorageService.SaveAudioFileAsync(audioFile);
            return CreatedAtAction(nameof(GetAudio), new { id = savedFile.Id }, savedFile);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid audio file upload attempt");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading audio file");
            return StatusCode(500, new { error = "Internal server error processing file" });
        }
    }

    /// <summary>
    /// Upload an audio file for background (asynchronous) processing.
    /// Returns 202 Accepted with a job id that can be polled via the status endpoint.
    /// </summary>
    [HttpPost("upload-background")]
    [ProducesResponseType(typeof(BackgroundUploadResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadAudioBackground(IFormFile audioFile)
    {
        try
        {
            if (audioFile == null || audioFile.Length == 0)
            {
                return BadRequest(new { error = "Audio file cannot be empty" });
            }

            var tempPath = Path.Combine(
                Path.GetTempPath(),
                $"audio_{Guid.NewGuid():N}{Path.GetExtension(audioFile.FileName)}");

            using (var stream = new FileStream(tempPath, FileMode.Create))
            {
                await audioFile.CopyToAsync(stream);
            }

            var jobId = await _backgroundProcessor.EnqueueAudioProcessingAsync(
                tempPath,
                audioFile.FileName);

            var response = new BackgroundUploadResponse
            {
                JobId = jobId,
                Status = "Queued",
                Message = "Audio file is being processed in the background",
                StatusCheckUrl = $"/api/v1/audio/status/{jobId}"
            };

            return AcceptedAtAction(
                nameof(GetProcessingStatus),
                routeValues: new { jobId },
                value: response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enqueueing background audio processing");
            return StatusCode(500, new { error = "Internal server error" });
        }
    }

    /// <summary>
    /// Upload multiple audio files for parallel batch processing.
    /// </summary>
    [HttpPost("batch-upload")]
    [ProducesResponseType(typeof(BatchProcessingResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BatchUploadAudio([FromForm] List<IFormFile> audioFiles)
    {
        try
        {
            if (audioFiles == null || audioFiles.Count == 0)
            {
                return BadRequest(new { error = "No files provided" });
            }

            var tempPaths = new List<string>();

            foreach (var file in audioFiles)
            {
                var tempPath = Path.Combine(
                    Path.GetTempPath(),
                    $"audio_{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}");

                using var stream = new FileStream(tempPath, FileMode.Create);
                await file.CopyToAsync(stream);

                tempPaths.Add(tempPath);
            }

            var result = await _batchProcessor.ProcessMultipleFilesAsync(tempPaths);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing batch upload");
            return StatusCode(500, new { error = "Internal server error" });
        }
    }

    /// <summary>
    /// Poll the processing status of a background job.
    /// </summary>
    [HttpGet("status/{jobId}")]
    [ProducesResponseType(typeof(AudioProcessingStatus), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProcessingStatus(Guid jobId)
    {
        var status = await _backgroundProcessor.GetProcessingStatusAsync(jobId);

        if (status == null)
        {
            return NotFound(new { error = "Job not found" });
        }

        return Ok(status);
    }

    /// <summary>
    /// Get audio file metadata by ID.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(AudioFile), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAudio(Guid id)
    {
        var audioFile = await _audioStorageService.GetAudioFileAsync(id);
        if (audioFile == null)
        {
            return NotFound(new { error = "File not found" });
        }

        return Ok(audioFile);
    }

    /// <summary>
    /// Get all audio files ordered by upload date descending.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<AudioFile>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllAudio()
    {
        var audioFiles = await _audioStorageService.GetAllAudioFilesAsync();
        return Ok(audioFiles);
    }

    /// <summary>
    /// Get the most recent N audio files that have been fully transcribed.
    /// </summary>
    [HttpGet("recent/{count}")]
    [ProducesResponseType(typeof(List<AudioFile>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecentAudio(int count = 10)
    {
        var audioFiles = await _batchProcessor.GetRecentAudioFilesOptimizedAsync(count);
        return Ok(audioFiles);
    }
    
    /// <summary>
    /// Download the compressed audio file as a complete byte array.
    /// Prefer GET /{id}/stream for browser audio players.
    /// </summary>
    [HttpGet("{id}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadAudio(Guid id)
    {
        var result = await _audioStorageService.GetAudioFileBytesAsync(id);
        if (result == null)
        {
            return NotFound(new { error = "File not found" });
        }

        var (fileBytes, contentType, fileName) = result.Value;
        return File(fileBytes, contentType, fileName);
    }
    
    [HttpGet("{id}/stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status416RangeNotSatisfiable)]
    public async Task<IActionResult> StreamAudio(
        Guid id,
        [FromQuery] string? filter = null,
        [FromQuery] float cutoff = 1000f)
    {
        var audioFile = await _audioStorageService.GetAudioFileAsync(id);
        if (audioFile == null)
        {
            return NotFound(new { error = "File not found" });
        }

        // Validate the filter name early so we can return 400 before doing any I/O.
        if (!string.IsNullOrWhiteSpace(filter) && !IsKnownFilter(filter))
        {
            return BadRequest(new
            {
                error = $"Unknown filter '{filter}'. Valid values: LowPass, HighPass, LowPass_FFT, HighPass_FFT"
            });
        }

        try
        {
            var applyFilter = !string.IsNullOrWhiteSpace(filter);

            if (!applyFilter)
            {
                _logger.LogInformation(
                    "Streaming unfiltered audio {ObjectName} for file {FileId}",
                    audioFile.ObjectName,
                    id);

                var metadata = await _objectStorageService.GetObjectMetadataAsync(audioFile.ObjectName);
                var rawStream = await _objectStorageService.StreamObjectRangeAsync(audioFile.ObjectName);

                return File(
                    fileStream: rawStream,
                    contentType: metadata.ContentType,
                    fileDownloadName: null,
                    lastModified: null,
                    entityTag: null,
                    enableRangeProcessing: true);
            }
            else
            {
                _logger.LogInformation(
                    "Streaming audio {ObjectName} with on-demand filter={Filter} cutoff={Cutoff} Hz for file {FileId}",
                    audioFile.ObjectName,
                    filter,
                    cutoff,
                    id);

                var tempInputPath = await DownloadToTempFileAsync(audioFile.ObjectName);

                try
                {
                    var filterResult = await _filterService.ApplyFilterOnDemandAsync(
                        tempInputPath,
                        filter!,
                        cutoff);

                    if (filterResult == null)
                    {
                        return BadRequest(new { error = $"Filter '{filter}' could not be applied" });
                    }

                    _logger.LogInformation(
                        "Filter {FilterType} applied in {Ms} ms for file {FileId}",
                        filterResult.FilterType,
                        filterResult.FilteringTimeMs,
                        id);

                    var filteredStream = await ReadAndDeleteTempFileAsync(filterResult.FilteredFilePath);

                    var contentType = ResolveContentType(filterResult.FilteredFilePath);

                    return File(
                        fileStream: filteredStream,
                        contentType: contentType,
                        fileDownloadName: null,
                        lastModified: null,
                        entityTag: null,
                        enableRangeProcessing: true);
                }
                finally
                {
                    DeleteTempFileSafe(tempInputPath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error streaming audio file {FileId} with filter={Filter}", id, filter);
            return StatusCode(500, new { error = "Error retrieving audio stream" });
        }
    }
    
    /// <summary>
    /// Delete an audio file and its associated object storage entry.
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAudio(Guid id)
    {
        var deleted = await _audioStorageService.DeleteAudioFileAsync(id);
        if (!deleted)
        {
            return NotFound(new { error = "File not found" });
        }

        return NoContent();
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new
        {
            status = "healthy",
            timestamp = DateTime.UtcNow,
            service = "audio-processor-api"
        });
    }
    
    /// <summary>
    /// Downloads an object from MinIO to a local temp file and returns its path.
    /// Using a file rather than a MemoryStream is required here because the filter
    /// service relies on NAudioUtils which expects a file-system path.
    /// </summary>
    private async Task<string> DownloadToTempFileAsync(string objectName)
    {
        var tempDir = Path.Combine(_environment.ContentRootPath, "FileStore");
        Directory.CreateDirectory(tempDir);

        var extension = Path.GetExtension(objectName);
        var tempPath = Path.Combine(tempDir, $"stream_temp_{Guid.NewGuid():N}{extension}");

        using var minioStream = await _objectStorageService.StreamObjectRangeAsync(objectName);
        using var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None,
            bufferSize: 81920, useAsync: true);

        await minioStream.CopyToAsync(fileStream);

        return tempPath;
    }

    /// <summary>
    /// Reads a temp file into a MemoryStream positioned at zero, then deletes the file.
    /// </summary>
    private static async Task<MemoryStream> ReadAndDeleteTempFileAsync(string filePath)
    {
        var memoryStream = new MemoryStream();

        await using (var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read,
                         FileShare.None, bufferSize: 81920, useAsync: true))
        {
            await fileStream.CopyToAsync(memoryStream);
        }

        // Delete after the stream is closed so the OS can release the file handle.
        System.IO.File.Delete(filePath);

        memoryStream.Position = 0;
        return memoryStream;
    }

    /// <summary>
    /// Deletes a temp file without throwing if the file does not exist or is locked.
    /// </summary>
    private void DeleteTempFileSafe(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        try
        {
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete temp file: {FilePath}", filePath);
        }
    }

    private static bool IsKnownFilter(string filter) =>
        filter is "LowPass" or "HighPass" or "LowPass_FFT" or "HighPass_FFT";

    private static string ResolveContentType(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".mp3" => "audio/mpeg",
            ".m4a" => "audio/mp4",
            ".wav" => "audio/wav",
            ".aac" => "audio/aac",
            _ => "application/octet-stream"
        };
}
