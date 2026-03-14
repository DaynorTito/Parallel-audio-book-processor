using AudioProcessorServer.Data;
using Microsoft.EntityFrameworkCore;

namespace AudioProcessorServer.Services;

public interface IParallelBatchProcessor
{
    Task<BatchProcessingResult> ProcessMultipleFilesAsync(IEnumerable<string> filePaths);
    Task<List<AudioFile>> GetRecentAudioFilesOptimizedAsync(int count);
}

public class BatchProcessingResult
{
    public int TotalFiles { get; set; }
    public int SuccessfulFiles { get; set; }
    public int FailedFiles { get; set; }
    public double TotalProcessingTimeMs { get; set; }
    public List<string> ProcessedObjectNames { get; set; } = new();
    public List<string> Errors { get; set; } = new();
}

public class ParallelBatchProcessor : IParallelBatchProcessor
{
    private readonly IAudioProcessingOrchestrator _orchestrator;
    private readonly AudioDbContext _context;
    private readonly ILogger<ParallelBatchProcessor> _logger;

    public ParallelBatchProcessor(
        IAudioProcessingOrchestrator orchestrator,
        AudioDbContext context,
        ILogger<ParallelBatchProcessor> logger)
    {
        _orchestrator = orchestrator;
        _context = context;
        _logger = logger;
    }

    public async Task<BatchProcessingResult> ProcessMultipleFilesAsync(IEnumerable<string> filePaths)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var fileList = filePaths.ToList();
        
        _logger.LogInformation(
            "Starting parallel batch processing for {FileCount} files",
            fileList.Count);

        var result = new BatchProcessingResult
        {
            TotalFiles = fileList.Count
        };

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = Environment.ProcessorCount,
            CancellationToken = CancellationToken.None
        };

        var successfulResults = new System.Collections.Concurrent.ConcurrentBag<string>();
        var errors = new System.Collections.Concurrent.ConcurrentBag<string>();

        await Parallel.ForEachAsync(fileList, options, async (filePath, ct) =>
        {
            try
            {
                var fileName = Path.GetFileName(filePath);
                _logger.LogInformation(
                    "Processing file {FileName} on thread {ThreadId}",
                    fileName,
                    Thread.CurrentThread.ManagedThreadId);

                var processingResult = await _orchestrator.ProcessAudioFileAsync(
                    filePath,
                    fileName);

                successfulResults.Add(processingResult.ObjectName);

                _logger.LogInformation(
                    "Successfully processed {FileName} -> {ObjectName}",
                    fileName,
                    processingResult.ObjectName);
            }
            catch (Exception ex)
            {
                var errorMsg = $"Failed to process {filePath}: {ex.Message}";
                errors.Add(errorMsg);
                _logger.LogError(ex, "Error processing file: {FilePath}", filePath);
            }
        });

        stopwatch.Stop();

        result.SuccessfulFiles = successfulResults.Count;
        result.FailedFiles = errors.Count;
        result.ProcessedObjectNames = successfulResults.ToList();
        result.Errors = errors.ToList();
        result.TotalProcessingTimeMs = stopwatch.ElapsedMilliseconds;

        _logger.LogInformation(
            "Batch processing completed: {Successful}/{Total} successful in {Time} ms",
            result.SuccessfulFiles,
            result.TotalFiles,
            result.TotalProcessingTimeMs);

        return result;
    }

    public async Task<List<AudioFile>> GetRecentAudioFilesOptimizedAsync(int count)
    {
        var allFiles = await _context.AudioFiles
            .OrderByDescending(a => a.UploadedAt)
            .Take(count * 2)
            .ToListAsync();

        var processedFiles = allFiles
            .AsParallel()
            .WithDegreeOfParallelism(Environment.ProcessorCount)
            .Where(f => !string.IsNullOrEmpty(f.Summary))
            .OrderByDescending(f => f.UploadedAt)
            .Take(count)
            .ToList();

        _logger.LogInformation(
            "Retrieved {Count} files using PLINQ parallel processing",
            processedFiles.Count);

        return processedFiles;
    }
}
