using System.Diagnostics;

namespace AudioProcessorServer.Services.Sequential;

public class SequentialAudioProcessingOrchestrator : IAudioProcessingOrchestrator
{
    private readonly IAudioCompressionService _compressionService;
    private readonly ISpeechToTextService _speechToTextService;
    private readonly IObjectStorageService _objectStorageService;
    private readonly ILogger<SequentialAudioProcessingOrchestrator> _logger;


    public SequentialAudioProcessingOrchestrator(
        IAudioCompressionService compressionService,
        ISpeechToTextService speechToTextService,
        IObjectStorageService objectStorageService,
        IAudioFilterService filterService,
        ILogger<SequentialAudioProcessingOrchestrator> logger)
    {
        _compressionService = compressionService;
        _speechToTextService = speechToTextService;
        _objectStorageService = objectStorageService;
        _logger = logger;
    }

    public async Task<ProcessingResult> ProcessAudioFileAsync(string tempFilePath, string originalFileName)
    {
        var totalStopwatch = Stopwatch.StartNew();
        _logger.LogInformation(
            "Starting SEQUENTIAL audio processing for file: {FileName}",
            originalFileName);

        try
        {
            _logger.LogInformation("Step 1: Compressing audio file");
            var compressionResult = await _compressionService.CompressAudioFileAsync(tempFilePath);
            _logger.LogInformation("Compression completed in {Time} ms", compressionResult.CompressionTimeMs);

            _logger.LogInformation("Step 2: Transcribing audio file");
            var transcriptionResult = await _speechToTextService.TranscribeAudioAsync(tempFilePath);
            _logger.LogInformation("Transcription completed in {Time} ms", transcriptionResult.TranscriptionTimeMs);

            _logger.LogInformation("Step 3: Uploading to MinIO");
            var objectName = Path.GetFileName(compressionResult.CompressedFilePath);
            await _objectStorageService.UploadFileAsync(compressionResult.CompressedFilePath, objectName);

            if (File.Exists(compressionResult.CompressedFilePath))
            {
                File.Delete(compressionResult.CompressedFilePath);
            }

            totalStopwatch.Stop();

            var sequentialTime = compressionResult.CompressionTimeMs + transcriptionResult.TranscriptionTimeMs;
            var actualTime = totalStopwatch.ElapsedMilliseconds;
            
            _logger.LogInformation(
                "SEQUENTIAL processing completed. Compression: {CompressionTime} ms + Transcription: {TranscriptionTime} ms = Total: {TotalTime} ms",
                compressionResult.CompressionTimeMs,
                transcriptionResult.TranscriptionTimeMs,
                actualTime);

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
                TotalProcessingTimeMs = actualTime
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during sequential audio processing");
            throw;
        }
    }
}
