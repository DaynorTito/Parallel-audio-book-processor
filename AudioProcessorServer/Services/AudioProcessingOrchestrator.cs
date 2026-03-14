using System.Collections.Concurrent;
using System.Diagnostics;

namespace AudioProcessorServer.Services;

public interface IAudioProcessingOrchestrator
{
    Task<ProcessingResult> ProcessAudioFileAsync(string tempFilePath, string originalFileName);
}

public class ProcessingResult
{
    public string ObjectName { get; set; } = string.Empty;
    public long OriginalSizeBytes { get; set; }
    public long CompressedSizeBytes { get; set; }
    public double CompressionTimeMs { get; set; }
    public double CompressionRatio { get; set; }
    public string FullTranscription { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public double TranscriptionTimeMs { get; set; }
    public double TotalProcessingTimeMs { get; set; }
}

public class AudioProcessingOrchestrator : IAudioProcessingOrchestrator
{
    private readonly IAudioCompressionService _compressionService;
    private readonly ISpeechToTextService _speechToTextService;
    private readonly IObjectStorageService _objectStorageService;
    private readonly ILogger<AudioProcessingOrchestrator> _logger;
    private readonly SemaphoreSlim _processingLimiter;
    

    public AudioProcessingOrchestrator(
        IAudioCompressionService compressionService,
        ISpeechToTextService speechToTextService,
        IObjectStorageService objectStorageService,
        ILogger<AudioProcessingOrchestrator> logger)
    {
        _compressionService = compressionService;
        _speechToTextService = speechToTextService;
        _objectStorageService = objectStorageService;
        _logger = logger;
        _processingLimiter = new SemaphoreSlim(Environment.ProcessorCount, Environment.ProcessorCount);
    }

   public async Task<ProcessingResult> ProcessAudioFileAsync(string tempFilePath, string originalFileName)
    {
        await _processingLimiter.WaitAsync();

        try
        {
            var totalStopwatch = Stopwatch.StartNew();
            _logger.LogInformation(
                "Starting parallel audio processing using TPL for file: {FileName}",
                originalFileName);

            CompressionResult? compressionResult = null;
            TranscriptionResult? transcriptionResult = null;
            var exceptions = new ConcurrentBag<Exception>();

            var compressionTask = Task.Run(async () =>
            {
                try
                {
                    _logger.LogInformation(
                        "[Task {TaskId}] Starting compression on thread {ThreadId}",
                        Task.CurrentId,
                        Thread.CurrentThread.ManagedThreadId);

                    compressionResult = await _compressionService.CompressAudioFileAsync(tempFilePath);

                    _logger.LogInformation(
                        "[Task {TaskId}] Compression completed in {ElapsedMs} ms",
                        Task.CurrentId,
                        compressionResult.CompressionTimeMs);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Task {TaskId}] Compression failed", Task.CurrentId);
                    exceptions.Add(ex);
                }
            });

            var transcriptionTask = Task.Run(async () =>
            {
                try
                {
                    _logger.LogInformation(
                        "[Task {TaskId}] Starting transcription on thread {ThreadId}",
                        Task.CurrentId,
                        Thread.CurrentThread.ManagedThreadId);

                    transcriptionResult = await _speechToTextService.TranscribeAudioAsync(tempFilePath);

                    _logger.LogInformation(
                        "[Task {TaskId}] Transcription completed in {ElapsedMs} ms",
                        Task.CurrentId,
                        transcriptionResult.TranscriptionTimeMs);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Task {TaskId}] Transcription failed", Task.CurrentId);
                    exceptions.Add(ex);
                }
            });
            
            await Task.WhenAll(compressionTask, transcriptionTask);

            if (exceptions.Any())
            {
                throw new AggregateException("One or more processing tasks failed", exceptions);
            }

            if (compressionResult == null || transcriptionResult == null)
            {
                throw new InvalidOperationException("Processing failed: results are null");
            }

            var objectName = Path.GetFileName(compressionResult.CompressedFilePath);
            await _objectStorageService.UploadFileAsync(compressionResult.CompressedFilePath, objectName);
            
            if (File.Exists(compressionResult.CompressedFilePath))
            {
                File.Delete(compressionResult.CompressedFilePath);
            }

            totalStopwatch.Stop();

            _logger.LogInformation(
                "Audio processing completed using TPL. Total time: {TotalTime} ms, Compression: {CompressionTime} ms, Transcription: {TranscriptionTime} ms, Parallel efficiency: {Efficiency:P2}",
                totalStopwatch.ElapsedMilliseconds,
                compressionResult.CompressionTimeMs,
                transcriptionResult.TranscriptionTimeMs,
                CalculateParallelEfficiency(
                    compressionResult.CompressionTimeMs,
                    transcriptionResult.TranscriptionTimeMs,
                    totalStopwatch.ElapsedMilliseconds));

            return new ProcessingResult
            {
                ObjectName = objectName,
                OriginalSizeBytes = compressionResult.OriginalSizeBytes,
                CompressedSizeBytes = compressionResult.CompressedSizeBytes,
                CompressionTimeMs = compressionResult.CompressionTimeMs,
                CompressionRatio = compressionResult.CompressionRatio,
                FullTranscription = transcriptionResult.FullTranscription,
                Summary = transcriptionResult.Summary,
                TranscriptionTimeMs = transcriptionResult.TranscriptionTimeMs,
                TotalProcessingTimeMs = totalStopwatch.ElapsedMilliseconds
            };
        }
        finally
        {
            _processingLimiter.Release();
        }
    }
    private static double CalculateParallelEfficiency(
        double compressionTime,
        double transcriptionTime,
        double totalTime)
    {
        var sequentialTime = compressionTime + transcriptionTime;
        if (sequentialTime == 0) return 0;
        
        var timeSaved = sequentialTime - totalTime;
        return timeSaved / sequentialTime;
    }
}
