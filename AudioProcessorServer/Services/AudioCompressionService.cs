using System.Diagnostics;

namespace AudioProcessorServer.Services;

public class AudioCompressionService : IAudioCompressionService
{
    private readonly ILogger<AudioCompressionService> _logger;
    private const string AacCodec = "aac";
    private const string AacBitrate = "128k";

    public AudioCompressionService(ILogger<AudioCompressionService> logger)
    {
        _logger = logger;
    }

    public async Task<CompressionResult> CompressAudioFileAsync(string inputPath)
    {
        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("Input audio file not found", inputPath);
        }

        var originalSize = new FileInfo(inputPath).Length;
        var outputPath = GenerateOutputPath(inputPath);

        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation("Starting audio compression for file: {InputPath}", inputPath);
        _logger.LogInformation("Original file size: {OriginalSize} bytes", originalSize);

        await CompressToAacAsync(inputPath, outputPath);

        stopwatch.Stop();

        var compressedSize = new FileInfo(outputPath).Length;
        var compressionRatio = (double)compressedSize / originalSize;

        _logger.LogInformation("Compression completed in {ElapsedMs} ms", stopwatch.ElapsedMilliseconds);
        _logger.LogInformation("Compressed file size: {CompressedSize} bytes", compressedSize);
        _logger.LogInformation("Compression ratio: {CompressionRatio:P2}", compressionRatio);

        return new CompressionResult
        {
            CompressedFilePath = outputPath,
            OriginalSizeBytes = originalSize,
            CompressedSizeBytes = compressedSize,
            CompressionTimeMs = stopwatch.ElapsedMilliseconds,
            CompressionRatio = compressionRatio
        };
    }

    public async Task<string> CompressToAacAsync(string inputPath, string outputPath)
    {
        var ffmpegArgs = BuildFfmpegArguments(inputPath, outputPath);

        var processStartInfo = new ProcessStartInfo
        {
            FileName = "ffmpeg",
            Arguments = ffmpegArgs,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        try
        {
            using var process = Process.Start(processStartInfo);
            if (process == null)
            {
                throw new InvalidOperationException("Failed to start FFmpeg process");
            }

            var errorOutput = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
            {
                _logger.LogError("FFmpeg compression failed with exit code {ExitCode}. Error: {Error}",
                    process.ExitCode, errorOutput);
                throw new InvalidOperationException($"FFmpeg compression failed: {errorOutput}");
            }

            if (!File.Exists(outputPath))
            {
                throw new InvalidOperationException("Compressed file was not created");
            }

            return outputPath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during audio compression");
            
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
            
            throw;
        }
    }

    private static string BuildFfmpegArguments(string inputPath, string outputPath)
    {
        return $"-i \"{inputPath}\" -c:a {AacCodec} -b:a {AacBitrate} -y \"{outputPath}\"";
    }

    private static string GenerateOutputPath(string inputPath)
    {
        var directory = Path.GetDirectoryName(inputPath);
        var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(inputPath);
        return Path.Combine(directory ?? string.Empty, $"{fileNameWithoutExtension}_compressed.m4a");
    }
}
