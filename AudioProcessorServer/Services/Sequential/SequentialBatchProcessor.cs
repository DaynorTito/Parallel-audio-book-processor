using System.Diagnostics;
using AudioProcessorServer.Data;
using Microsoft.EntityFrameworkCore;

namespace AudioProcessorServer.Services.Sequential;

public class SequentialBatchProcessor : IParallelBatchProcessor
{
    private readonly IAudioProcessingOrchestrator _orchestrator;
    private readonly AudioDbContext _context;
    private readonly ILogger<SequentialBatchProcessor> _logger;

    public SequentialBatchProcessor(
        IAudioProcessingOrchestrator orchestrator,
        AudioDbContext context,
        ILogger<SequentialBatchProcessor> logger)
    {
        _orchestrator = orchestrator;
        _context = context;
        _logger = logger;
    }

    public async Task<BatchProcessingResult> ProcessMultipleFilesAsync(IEnumerable<string> filePaths)
    {
        var stopwatch = Stopwatch.StartNew();
        var fileList = filePaths.ToList();
        
        _logger.LogInformation(
            "Starting SEQUENTIAL batch processing for {FileCount} files",
            fileList.Count);

        var result = new BatchProcessingResult
        {
            TotalFiles = fileList.Count
        };

        var successfulResults = new List<string>();
        var errors = new List<string>();

        foreach (var filePath in fileList)
        {
            try
            {
                var fileName = Path.GetFileName(filePath);
                _logger.LogInformation("Processing file {FileName} sequentially", fileName);

                var processingResult = await _orchestrator.ProcessAudioFileAsync(filePath, fileName);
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
        }

        stopwatch.Stop();

        result.SuccessfulFiles = successfulResults.Count;
        result.FailedFiles = errors.Count;
        result.ProcessedObjectNames = successfulResults;
        result.Errors = errors;
        result.TotalProcessingTimeMs = stopwatch.ElapsedMilliseconds;

        _logger.LogInformation(
            "SEQUENTIAL batch processing completed: {Successful}/{Total} successful in {Time} ms",
            result.SuccessfulFiles,
            result.TotalFiles,
            result.TotalProcessingTimeMs);

        return result;
    }

    public async Task<List<AudioFile>> GetRecentAudioFilesOptimizedAsync(int count)
    {
        _logger.LogInformation("Retrieving {Count} files using SEQUENTIAL LINQ processing", count);

        var allFiles = await _context.AudioFiles
            .OrderByDescending(a => a.UploadedAt)
            .Take(count * 2)
            .ToListAsync();

        var processedFiles = allFiles
            .Where(f => !string.IsNullOrEmpty(f.Summary))
            .OrderByDescending(f => f.UploadedAt)
            .Take(count)
            .ToList();

        return processedFiles;
    }
}