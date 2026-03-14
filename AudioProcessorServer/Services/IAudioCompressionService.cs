namespace AudioProcessorServer.Services;

public interface IAudioCompressionService
{
    Task<string> CompressToAacAsync(string inputPath, string outputPath);
    Task<CompressionResult> CompressAudioFileAsync(string inputPath);
}

public class CompressionResult
{
    public string CompressedFilePath { get; set; } = string.Empty;
    public long OriginalSizeBytes { get; set; }
    public long CompressedSizeBytes { get; set; }
    public double CompressionTimeMs { get; set; }
    public double CompressionRatio { get; set; }
}
