using System.Diagnostics;
using AudioProcessorServer.Utils;
using MathNet.Numerics;
using MathNet.Numerics.IntegralTransforms;

namespace AudioProcessorServer.Services;

public interface IAudioFilterService
{
    Task<FilterResult> ApplyLowPassFilterAsync(string inputPath, float cutoffHz);
    Task<FilterResult> ApplyHighPassFilterAsync(string inputPath, float cutoffHz);
    Task<FilterResult> ApplyFrequencyDomainLowPassAsync(string inputPath, float cutoffHz);
    Task<FilterResult> ApplyFrequencyDomainHighPassAsync(string inputPath, float cutoffHz);
    
    Task<FilterResult?> ApplyFilterOnDemandAsync(string inputPath, string filterType, float cutoffHz);
}

public class FilterResult
{
    public string FilteredFilePath { get; set; } = string.Empty;
    public string FilterType { get; set; } = string.Empty;
    public float CutoffFrequency { get; set; }
    public int SampleRate { get; set; }
    public int SampleCount { get; set; }
    public double FilteringTimeMs { get; set; }
}

public class AudioFilterService : IAudioFilterService
{
    private readonly ILogger<AudioFilterService> _logger;
    private readonly string _tempPath;

    public AudioFilterService(
        IWebHostEnvironment environment,
        ILogger<AudioFilterService> logger)
    {
        _logger = logger;
        _tempPath = Path.Combine(environment.ContentRootPath, "FileStore", "Filtered");

        if (!Directory.Exists(_tempPath))
        {
            Directory.CreateDirectory(_tempPath);
        }
    }

    public Task<FilterResult?> ApplyFilterOnDemandAsync(
        string inputPath,
        string filterType,
        float cutoffHz)
    {
        _logger.LogInformation(
            "On-demand filter requested: type={FilterType}, cutoff={Cutoff} Hz, file={InputPath}",
            filterType,
            cutoffHz,
            inputPath);

        return filterType switch
        {
            "LowPass"      => WrapAsync(ApplyLowPassFilterAsync(inputPath, cutoffHz)),
            "HighPass"     => WrapAsync(ApplyHighPassFilterAsync(inputPath, cutoffHz)),
            "LowPass_FFT"  => WrapAsync(ApplyFrequencyDomainLowPassAsync(inputPath, cutoffHz)),
            "HighPass_FFT" => WrapAsync(ApplyFrequencyDomainHighPassAsync(inputPath, cutoffHz)),
            _              => Task.FromResult<FilterResult?>(null)
        };

        static async Task<FilterResult?> WrapAsync(Task<FilterResult> inner) => await inner;
    }

    public async Task<FilterResult> ApplyLowPassFilterAsync(string inputPath, float cutoffHz)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        _logger.LogInformation(
            "Applying time-domain low-pass filter with cutoff: {Cutoff} Hz",
            cutoffHz);

        var wavPath = await EnsureWavAsync(inputPath);

        try
        {
            var (samples, sampleRate) = await NAudioUtils.LoadAudioAsync(wavPath);
            var filtered = ApplyLowPassFilter(samples, cutoffHz, sampleRate);

            var outputPath = GenerateOutputPath(inputPath, "lowpass", cutoffHz);
            await NAudioUtils.SaveAudioAsync(filtered, sampleRate, outputPath);

            stopwatch.Stop();

            _logger.LogInformation(
                "Low-pass filter applied in {Time} ms. Output: {Path}",
                stopwatch.ElapsedMilliseconds, outputPath);

            return new FilterResult
            {
                FilteredFilePath = outputPath,
                FilterType       = "LowPass_TimeDomain",
                CutoffFrequency  = cutoffHz,
                SampleRate       = sampleRate,
                SampleCount      = samples.Length,
                FilteringTimeMs  = stopwatch.ElapsedMilliseconds
            };
        }
        finally
        {
            DeleteTempWavSafe(wavPath, inputPath);
        }
    }

    public async Task<FilterResult> ApplyHighPassFilterAsync(string inputPath, float cutoffHz)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        _logger.LogInformation(
            "Applying time-domain high-pass filter with cutoff: {Cutoff} Hz",
            cutoffHz);

        var wavPath = await EnsureWavAsync(inputPath);

        try
        {
            var (samples, sampleRate) = await NAudioUtils.LoadAudioAsync(wavPath);
            var filtered = ApplyHighPassFilter(samples, cutoffHz, sampleRate);

            var outputPath = GenerateOutputPath(inputPath, "highpass", cutoffHz);
            await NAudioUtils.SaveAudioAsync(filtered, sampleRate, outputPath);

            stopwatch.Stop();

            _logger.LogInformation(
                "High-pass filter applied in {Time} ms. Output: {Path}",
                stopwatch.ElapsedMilliseconds, outputPath);

            return new FilterResult
            {
                FilteredFilePath = outputPath,
                FilterType       = "HighPass_TimeDomain",
                CutoffFrequency  = cutoffHz,
                SampleRate       = sampleRate,
                SampleCount      = samples.Length,
                FilteringTimeMs  = stopwatch.ElapsedMilliseconds
            };
        }
        finally
        {
            DeleteTempWavSafe(wavPath, inputPath);
        }
    }


    public async Task<FilterResult> ApplyFrequencyDomainLowPassAsync(string inputPath, float cutoffHz)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        _logger.LogInformation(
            "Applying frequency-domain low-pass filter with cutoff: {Cutoff} Hz",
            cutoffHz);

        var wavPath = await EnsureWavAsync(inputPath);

        try
        {
            var (samples, sampleRate) = await NAudioUtils.LoadAudioAsync(wavPath);

            // FFT is CPU-intensive; run it on the thread pool to free the request thread.
            var filtered = await Task.Run(() =>
                ApplyFrequencyDomainFilter(samples, cutoffHz, sampleRate, isLowPass: true));

            var outputPath = GenerateOutputPath(inputPath, "lowpass_fft", cutoffHz);
            await NAudioUtils.SaveAudioAsync(filtered, sampleRate, outputPath);

            stopwatch.Stop();

            _logger.LogInformation(
                "Frequency-domain low-pass filter applied in {Time} ms. Output: {Path}",
                stopwatch.ElapsedMilliseconds, outputPath);

            return new FilterResult
            {
                FilteredFilePath = outputPath,
                FilterType       = "LowPass_FrequencyDomain",
                CutoffFrequency  = cutoffHz,
                SampleRate       = sampleRate,
                SampleCount      = samples.Length,
                FilteringTimeMs  = stopwatch.ElapsedMilliseconds
            };
        }
        finally
        {
            DeleteTempWavSafe(wavPath, inputPath);
        }
    }

    public async Task<FilterResult> ApplyFrequencyDomainHighPassAsync(string inputPath, float cutoffHz)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        _logger.LogInformation(
            "Applying frequency-domain high-pass filter with cutoff: {Cutoff} Hz",
            cutoffHz);

        var wavPath = await EnsureWavAsync(inputPath);

        try
        {
            var (samples, sampleRate) = await NAudioUtils.LoadAudioAsync(wavPath);

            var filtered = await Task.Run(() =>
                ApplyFrequencyDomainFilter(samples, cutoffHz, sampleRate, isLowPass: false));

            var outputPath = GenerateOutputPath(inputPath, "highpass_fft", cutoffHz);
            await NAudioUtils.SaveAudioAsync(filtered, sampleRate, outputPath);

            stopwatch.Stop();

            _logger.LogInformation(
                "Frequency-domain high-pass filter applied in {Time} ms. Output: {Path}",
                stopwatch.ElapsedMilliseconds, outputPath);

            return new FilterResult
            {
                FilteredFilePath = outputPath,
                FilterType       = "HighPass_FrequencyDomain",
                CutoffFrequency  = cutoffHz,
                SampleRate       = sampleRate,
                SampleCount      = samples.Length,
                FilteringTimeMs  = stopwatch.ElapsedMilliseconds
            };
        }
        finally
        {
            DeleteTempWavSafe(wavPath, inputPath);
        }
    }

  
    private async Task<string> EnsureWavAsync(string inputPath)
    {
        var extension = Path.GetExtension(inputPath).ToLowerInvariant();

        if (extension == ".wav")
        {
            return inputPath;
        }

        var wavPath = Path.ChangeExtension(inputPath, ".wav");

        _logger.LogInformation(
            "Converting {Input} to WAV via FFmpeg before filtering",
            inputPath);
        
        var ffmpegArgs =
            $"-i \"{inputPath}\" -ar 44100 -ac 1 -c:a pcm_s16le -y \"{wavPath}\"";

        var psi = new ProcessStartInfo
        {
            FileName               = "ffmpeg",
            Arguments              = ffmpegArgs,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            UseShellExecute        = false,
            CreateNoWindow         = true
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start FFmpeg process for WAV conversion");

        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var stderr = await stderrTask;

        if (process.ExitCode != 0 || !System.IO.File.Exists(wavPath))
        {
            throw new InvalidOperationException(
                $"FFmpeg WAV conversion failed (exit {process.ExitCode}): {stderr}");
        }

        _logger.LogInformation(
            "WAV conversion complete: {WavPath}",
            wavPath);

        return wavPath;
    }
    
    private void DeleteTempWavSafe(string wavPath, string originalInputPath)
    {
        if (string.Equals(wavPath, originalInputPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            if (System.IO.File.Exists(wavPath))
            {
                System.IO.File.Delete(wavPath);
                _logger.LogInformation("Deleted temporary WAV file: {WavPath}", wavPath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete temporary WAV file: {WavPath}", wavPath);
        }
    }

    private static float[] ApplyLowPassFilter(float[] input, float cutoffHz, int sampleRate)
    {
        float rc    = 1.0f / (2.0f * MathF.PI * cutoffHz);
        float dt    = 1.0f / sampleRate;
        float alpha = dt / (rc + dt);

        var output = new float[input.Length];
        output[0] = input[0];

        for (int i = 1; i < input.Length; i++)
        {
            output[i] = alpha * input[i] + (1 - alpha) * output[i - 1];
        }

        return output;
    }

    private static float[] ApplyHighPassFilter(float[] input, float cutoffHz, int sampleRate)
    {
        float rc    = 1.0f / (2.0f * MathF.PI * cutoffHz);
        float dt    = 1.0f / sampleRate;
        float alpha = rc / (rc + dt);

        var output = new float[input.Length];
        output[0] = input[0];

        for (int i = 1; i < input.Length; i++)
        {
            output[i] = alpha * (output[i - 1] + input[i] - input[i - 1]);
        }

        return output;
    }
    
    private static float[] ApplyFrequencyDomainFilter(
        float[] input,
        float cutoffHz,
        int sampleRate,
        bool isLowPass)
    {
        int fftSize = (int)Math.Pow(2, Math.Ceiling(Math.Log(input.Length) / Math.Log(2)));
        var complex = new System.Numerics.Complex[fftSize];

        Parallel.For(0, input.Length, i =>
        {
            complex[i] = new System.Numerics.Complex(input[i], 0);
        });

        Fourier.Forward(complex, FourierOptions.Default);

        int cutoffBin = (int)(cutoffHz * fftSize / sampleRate);

        if (isLowPass)
        {
            Parallel.For(cutoffBin, complex.Length, i =>
            {
                complex[i] = System.Numerics.Complex.Zero;
            });
        }
        else
        {
            Parallel.For(0, cutoffBin, i =>
            {
                complex[i] = System.Numerics.Complex.Zero;
            });
        }

        Fourier.Inverse(complex, FourierOptions.Default);

        var output = new float[input.Length];
        for (int i = 0; i < output.Length; i++)
        {
            output[i] = (float)complex[i].Real;
        }

        return output;
    }
    
    private string GenerateOutputPath(string inputPath, string filterType, float cutoffHz)
    {
        var fileName  = Path.GetFileNameWithoutExtension(inputPath);
        var extension = Path.GetExtension(inputPath);
        var outputFileName = $"{fileName}_{filterType}_{cutoffHz}Hz{extension}";
        return Path.Combine(_tempPath, outputFileName);
    }
}
