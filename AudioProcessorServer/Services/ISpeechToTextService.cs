namespace AudioProcessorServer.Services;

public interface ISpeechToTextService
{
    Task<TranscriptionResult> TranscribeAudioAsync(string audioFilePath);
    Task<string> GenerateSummaryAsync(string transcription, int maxLength = 50);
}

public class TranscriptionResult
{
    public string FullTranscription { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public double TranscriptionTimeMs { get; set; }
    public int TranscriptionLength { get; set; }
}
