using AudioProcessorServer.Data;

namespace AudioProcessorServer.Services;

public interface IAudioStorageService
{
    Task<AudioFile> SaveAudioFileAsync(IFormFile audioFile);
    Task<AudioFile?> GetAudioFileAsync(Guid id);
    Task<List<AudioFile>> GetAllAudioFilesAsync();
    Task<bool> DeleteAudioFileAsync(Guid id);
    Task<(byte[] fileBytes, string contentType, string fileName)?> GetAudioFileBytesAsync(Guid id);
}