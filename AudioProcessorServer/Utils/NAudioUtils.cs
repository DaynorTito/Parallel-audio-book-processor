using NAudio.Wave;

namespace AudioProcessorServer.Utils;

public static class NAudioUtils
{
    public static (float[] samples, int sampleRate) LoadAudio(string audioPath)
    {
        using var reader = new AudioFileReader(audioPath);
        var sampleRate = reader.WaveFormat.SampleRate;
        var sampleCount = (int)(reader.Length / sizeof(float));
        var samples = new float[sampleCount];
        reader.Read(samples, 0, sampleCount);
        
        return (samples, sampleRate);
    }

    public static void SaveAudio(float[] samples, int sampleRate, string outputPath)
    {
        var waveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1);
        
        using var writer = new WaveFileWriter(outputPath, waveFormat);
        writer.WriteSamples(samples, 0, samples.Length);
    }

    public static async Task<(float[] samples, int sampleRate)> LoadAudioAsync(string audioPath)
    {
        return await Task.Run(() => LoadAudio(audioPath));
    }

    public static async Task SaveAudioAsync(float[] samples, int sampleRate, string outputPath)
    {
        await Task.Run(() => SaveAudio(samples, sampleRate, outputPath));
    }
}
