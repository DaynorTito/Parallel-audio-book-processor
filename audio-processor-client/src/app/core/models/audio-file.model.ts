export interface AudioFile {
  id: string;
  fileName: string;
  originalFileName: string;
  objectName: string;
  fileSizeBytes: number;
  contentType: string;
  uploadedAt: string;
  originalSizeBytes?: number;
  compressionTimeMs?: number;
  compressionRatio?: number;
  transcription?: string | null;
  summary?: string | null;
  transcriptionTimeMs?: number;
  totalProcessingTimeMs?: number;
}
