using System.Collections.Concurrent;
using System.Threading.Channels;
using AudioProcessorServer.Data;

namespace AudioProcessorServer.Services;

public interface IBackgroundAudioProcessor
{
    Task<Guid> EnqueueAudioProcessingAsync(string tempFilePath, string originalFileName);
    Task<AudioProcessingStatus?> GetProcessingStatusAsync(Guid jobId);
}

public class BackgroundUploadResponse
{
    public Guid JobId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string StatusCheckUrl { get; set; } = string.Empty;
}

public class AudioProcessingStatus
{
    public Guid JobId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ObjectName { get; set; }
    public string? Summary { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime EnqueuedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public double? TotalProcessingTimeMs { get; set; }
}

public class BackgroundAudioProcessor : BackgroundService, IBackgroundAudioProcessor
{
    private readonly Channel<AudioProcessingJob> _jobQueue;
    private readonly ConcurrentDictionary<Guid, AudioProcessingStatus> _jobStatuses;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BackgroundAudioProcessor> _logger;
    private readonly int _maxConcurrentJobs;

    public BackgroundAudioProcessor(
        IServiceScopeFactory scopeFactory,
        ILogger<BackgroundAudioProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _maxConcurrentJobs = Environment.ProcessorCount * 2;

        _jobQueue = Channel.CreateUnbounded<AudioProcessingJob>(new UnboundedChannelOptions
        {
            SingleReader = false,
            SingleWriter = false
        });

        _jobStatuses = new ConcurrentDictionary<Guid, AudioProcessingStatus>();

    }

    public async Task<Guid> EnqueueAudioProcessingAsync(string tempFilePath, string originalFileName)
    {
        var jobId = Guid.NewGuid();
        var job = new AudioProcessingJob
        {
            JobId = jobId,
            TempFilePath = tempFilePath,
            OriginalFileName = originalFileName
        };

        _jobStatuses[jobId] = new AudioProcessingStatus
        {
            JobId = jobId,
            Status = "Queued",
            EnqueuedAt = DateTime.UtcNow
        };

        await _jobQueue.Writer.WriteAsync(job);

        _logger.LogInformation(
            "Audio processing job {JobId} enqueued for file: {FileName}",
            jobId,
            originalFileName);

        return jobId;
    }

    public Task<AudioProcessingStatus?> GetProcessingStatusAsync(Guid jobId)
    {
        _jobStatuses.TryGetValue(jobId, out var status);
        return Task.FromResult(status);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Background audio processor started with {MaxConcurrent} concurrent workers",
            _maxConcurrentJobs);

        var workers = Enumerable.Range(0, _maxConcurrentJobs)
            .Select(i => ProcessJobsAsync(i, stoppingToken))
            .ToArray();

        await Task.WhenAll(workers);
    }

    private async Task ProcessJobsAsync(int workerId, CancellationToken stoppingToken)
    {
        _logger.LogInformation("Worker {WorkerId} started", workerId);

        await foreach (var job in _jobQueue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessJobAsync(job, workerId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Worker {WorkerId} failed to process job {JobId}", workerId, job.JobId);

                if (_jobStatuses.TryGetValue(job.JobId, out var status))
                {
                    status.Status = "Failed";
                    status.ErrorMessage = ex.Message;
                    status.CompletedAt = DateTime.UtcNow;
                }
            }
        }

        _logger.LogInformation("Worker {WorkerId} stopped", workerId);
    }

    private async Task ProcessJobAsync(AudioProcessingJob job, int workerId)
    {
        _logger.LogInformation(
            "Worker {WorkerId} processing job {JobId}",
            workerId,
            job.JobId);

        if (_jobStatuses.TryGetValue(job.JobId, out var status))
        {
            status.Status = "Processing";
        }

        using var scope = _scopeFactory.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<IAudioProcessingOrchestrator>();
        var context = scope.ServiceProvider.GetRequiredService<AudioDbContext>();

        var result = await orchestrator.ProcessAudioFileAsync(
            job.TempFilePath,
            job.OriginalFileName);

        var audioFile = new AudioFile
        {
            Id = Guid.NewGuid(),
            FileName = result.ObjectName,
            OriginalFileName = job.OriginalFileName,
            ObjectName = result.ObjectName,
            FileSizeBytes = result.CompressedSizeBytes,
            ContentType = "audio/mp4",
            UploadedAt = DateTime.UtcNow,
            OriginalSizeBytes = result.OriginalSizeBytes,
            CompressionTimeMs = result.CompressionTimeMs,
            CompressionRatio = result.CompressionRatio,
            Transcription = result.FullTranscription,
            Summary = result.Summary,
            TranscriptionTimeMs = result.TranscriptionTimeMs,
            TotalProcessingTimeMs = result.TotalProcessingTimeMs
        };

        context.AudioFiles.Add(audioFile);
        await context.SaveChangesAsync();

        if (status != null)
        {
            status.Status = "Completed";
            status.ObjectName = result.ObjectName;
            status.Summary = result.Summary;
            status.CompletedAt = DateTime.UtcNow;
            status.TotalProcessingTimeMs = result.TotalProcessingTimeMs;
        }

        if (File.Exists(job.TempFilePath))
        {
            File.Delete(job.TempFilePath);
        }

        _logger.LogInformation(
            "Worker {WorkerId} completed job {JobId} in {ProcessingTime} ms",
            workerId,
            job.JobId,
            result.TotalProcessingTimeMs);
    }

    private class AudioProcessingJob
    {
        public Guid JobId { get; set; }
        public string TempFilePath { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
    }
}
