using System.Diagnostics;
using Whisper.net;
using Whisper.net.Ggml;

namespace AudioProcessorServer.Services;

public class SpeechToTextService : ISpeechToTextService
{
    private readonly ILogger<SpeechToTextService> _logger;
    private readonly string _modelPath;
    private static readonly object _modelLock = new object();
    private static WhisperFactory? _factory;

    public SpeechToTextService(
        IConfiguration configuration,
        ILogger<SpeechToTextService> logger)
    {
        _logger = logger;
        _modelPath = configuration["Whisper:ModelPath"] ?? "Models/ggml-base.bin";
        InitializeModel();
    }

    private void InitializeModel()
    {
        lock (_modelLock)
        {
            if (_factory == null)
            {
                if (!File.Exists(_modelPath))
                {
                    _logger.LogWarning("Whisper model not found at {ModelPath}", _modelPath);
                    throw new FileNotFoundException("Whisper model not found", _modelPath);
                }

                _factory = WhisperFactory.FromPath(_modelPath);
                _logger.LogInformation("Whisper factory initialized from {ModelPath}", _modelPath);
            }
        }
    }

    public async Task<TranscriptionResult> TranscribeAudioAsync(string audioFilePath)
    {
        if (!File.Exists(audioFilePath))
        {
            throw new FileNotFoundException("Audio file not found for transcription", audioFilePath);
        }

        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation("Starting audio transcription for file: {FilePath}", audioFilePath);

        try
        {
            var wavFilePath = await ConvertToWavAsync(audioFilePath);
            
            var transcription = PerformTranscription(wavFilePath);
            
            if (wavFilePath != audioFilePath && File.Exists(wavFilePath))
            {
                File.Delete(wavFilePath);
            }
            
            stopwatch.Stop();

            var summary = await GenerateSummaryAsync(transcription, 50);

            _logger.LogInformation(
                "Transcription completed in {ElapsedMs} ms. Length: {Length} characters",
                stopwatch.ElapsedMilliseconds,
                transcription.Length);

            return new TranscriptionResult
            {
                FullTranscription = transcription,
                Summary = summary,
                TranscriptionTimeMs = stopwatch.ElapsedMilliseconds,
                TranscriptionLength = transcription.Length
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during audio transcription");
            throw;
        }
    }

    private async Task<string> ConvertToWavAsync(string audioFilePath)
    {
        var extension = Path.GetExtension(audioFilePath).ToLowerInvariant();
        
        if (extension == ".wav")
        {
            return audioFilePath;
        }

        var wavFilePath = Path.ChangeExtension(audioFilePath, ".wav");
        var ffmpegArgs = $"-i \"{audioFilePath}\" -ar 16000 -ac 1 -c:a pcm_s16le \"{wavFilePath}\"";

        var processStartInfo = new ProcessStartInfo
        {
            FileName = "ffmpeg",
            Arguments = ffmpegArgs,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(processStartInfo);
        if (process == null)
        {
            throw new InvalidOperationException("Failed to start FFmpeg for WAV conversion");
        }

        await process.WaitForExitAsync();

        if (process.ExitCode != 0 || !File.Exists(wavFilePath))
        {
            throw new InvalidOperationException("Failed to convert audio to WAV format");
        }

        _logger.LogInformation("Converted audio to WAV format: {WavFile}", wavFilePath);
        return wavFilePath;
    }

    private string PerformTranscription(string audioFilePath)
    {
        lock (_modelLock)
        {
            if (_factory == null)
            {
                throw new InvalidOperationException("Whisper factory not initialized");
            }

            using var processor = _factory.CreateBuilder()
                .WithLanguage("auto")
                .Build();

            using var fileStream = File.OpenRead(audioFilePath);
            
            var transcriptionBuilder = new System.Text.StringBuilder();
            
            foreach (var segment in processor.ProcessAsync(fileStream).ToBlockingEnumerable())
            {
                transcriptionBuilder.Append(segment.Text);
            }

            return transcriptionBuilder.ToString().Trim();
        }
    }

    public Task<string> GenerateSummaryAsync(string transcription, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(transcription))
        {
            return Task.FromResult(string.Empty);
        }

        var cleanedText = CleanTranscription(transcription);

        if (cleanedText.Length <= maxLength)
        {
            return Task.FromResult(cleanedText);
        }

        var summary = ExtractSummary(cleanedText, maxLength);

        _logger.LogInformation(
            "Generated summary. Original: {OriginalLength} chars, Summary: {SummaryLength} chars",
            cleanedText.Length,
            summary.Length);

        return Task.FromResult(summary);
    }

    private static string CleanTranscription(string text)
    {
        text = text.Trim();
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");
        return text;
    }

    private static string ExtractSummary(string text, int maxLength)
    {
        var sentences = text.Split(new[] { '.', '!', '?' }, StringSplitOptions.RemoveEmptyEntries);
        
        if (sentences.Length == 0)
        {
            return TruncateToMaxLength(text, maxLength);
        }

        var firstSentence = sentences[0].Trim();
        
        if (firstSentence.Length <= maxLength)
        {
            return firstSentence;
        }

        return TruncateToMaxLength(firstSentence, maxLength);
    }

    private static string TruncateToMaxLength(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        var truncated = text.Substring(0, maxLength - 3).Trim();
        var lastSpace = truncated.LastIndexOf(' ');
        
        if (lastSpace > maxLength / 2)
        {
            truncated = truncated.Substring(0, lastSpace);
        }

        return truncated + "...";
    }
}