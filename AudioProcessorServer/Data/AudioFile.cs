using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AudioProcessorServer.Data;

[Table("audio_files")]
public class AudioFile
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("file_name")]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [Column("original_file_name")]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    [Column("object_name")]
    public string ObjectName { get; set; } = string.Empty;

    [Column("file_size_bytes")]
    public long FileSizeBytes { get; set; }

    [Required]
    [MaxLength(100)]
    [Column("content_type")]
    public string ContentType { get; set; } = string.Empty;

    [Column("uploaded_at")]
    public DateTime UploadedAt { get; set; }

    [Column("original_size_bytes")]
    public long OriginalSizeBytes { get; set; }

    [Column("compression_time_ms")]
    public double CompressionTimeMs { get; set; }

    [Column("compression_ratio")]
    public double CompressionRatio { get; set; }

    [Column("transcription")]
    public string? Transcription { get; set; }

    [MaxLength(50)]
    [Column("summary")]
    public string? Summary { get; set; }

    [Column("transcription_time_ms")]
    public double TranscriptionTimeMs { get; set; }

    [Column("total_processing_time_ms")]
    public double TotalProcessingTimeMs { get; set; }
    
}
