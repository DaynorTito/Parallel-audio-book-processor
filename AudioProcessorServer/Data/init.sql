CREATE
EXTENSION IF NOT EXISTS "pgcrypto";
CREATE TABLE IF NOT EXISTS audio_files (
                                           id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    file_name VARCHAR(255) NOT NULL,
    original_file_name VARCHAR(255) NOT NULL,
    object_name VARCHAR(500) NOT NULL,
    file_size_bytes BIGINT NOT NULL,
    content_type VARCHAR(100) NOT NULL,
    uploaded_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    original_size_bytes BIGINT DEFAULT 0,
    compression_time_ms DOUBLE PRECISION DEFAULT 0,
    compression_ratio DOUBLE PRECISION DEFAULT 1.0,
    transcription TEXT,
    summary VARCHAR(50),
    transcription_time_ms DOUBLE PRECISION DEFAULT 0,
    total_processing_time_ms DOUBLE PRECISION DEFAULT 0
    );

CREATE INDEX IF NOT EXISTS idx_audio_files_uploaded_at
    ON audio_files(uploaded_at DESC);

CREATE INDEX IF NOT EXISTS idx_audio_files_content_type
    ON audio_files(content_type);

ALTER TABLE audio_files
    ADD COLUMN IF NOT EXISTS object_name VARCHAR(500);

ALTER TABLE audio_files
DROP COLUMN IF EXISTS file_path CASCADE;

ALTER TABLE audio_files
DROP COLUMN IF EXISTS file_url CASCADE;

ALTER TABLE audio_files
    ADD COLUMN IF NOT EXISTS transcription TEXT;

ALTER TABLE audio_files
    ADD COLUMN IF NOT EXISTS summary VARCHAR(50);

ALTER TABLE audio_files
    ADD COLUMN IF NOT EXISTS transcription_time_ms DOUBLE PRECISION DEFAULT 0;

ALTER TABLE audio_files
    ADD COLUMN IF NOT EXISTS total_processing_time_ms DOUBLE PRECISION DEFAULT 0;
