# Audio Processor - Backend API

A RESTful API built with C# and .NET 8 for processing audio files with features for upload, storage, metadata management, and future audio processing capabilities.


## Overview

This backend service provides a robust API for audio file management with the following capabilities:

- **Audio Upload**: Accept MP3 and WAV files up to 50MB
- **File Storage**: Store files in a local file system with organized structure
- **Metadata Management**: Track file information in PostgreSQL database
- **File Retrieval**: Download and stream audio files
- **Validation**: Ensure file format and size compliance

## Technology Stack

- **Framework**: ASP.NET Core 8.0
- **Language**: C# 12
- **Database**: PostgreSQL 14
- **ORM**: Entity Framework Core 8.0
- **API Documentation**: Swagger/OpenAPI
- **Logging**: Built-in ASP.NET Core logging
- **Containerization**: Docker


## Project Structure

```
AudioProcessorServer/
├── Controllers/
│   └── AudioController.cs          # REST API endpoints
├── Services/
│   ├── IAudioStorageService.cs     # Service interface
│   └── AudioStorageService.cs      # Business logic implementation
├── Models/
│   └── AudioFile.cs                # Data model
├── Data/
│   └── AudioDbContext.cs           # EF Core database context
├── FileStore/                      # Audio file storage directory
├── Properties/
│   └── launchSettings.json         # Launch configuration
├── Program.cs                      # Application entry point
├── appsettings.json                # Configuration
├── Dockerfile                      # Docker container definition
└── AudioProcessorServer.csproj     # Project file
```

## Getting Started

### Prerequisites

- .NET 8 SDK
- PostgreSQL 14 or Docker
- 4GB RAM minimum
- 10GB disk space for audio files

### Option 1: Docker (Recommended)

```bash
# Start database and API
docker-compose up --build

# API will be available at: http://localhost:5001
```

### Option 2: Local Development

#### 1. Setup Database

```bash
# Using Docker
docker run --name audio-processor-db \
  -e POSTGRES_PASSWORD=audio123 \
  -e POSTGRES_DB=audioprocessor \
  -p 5432:5432 \
  -d postgres:14
```

#### 2. Create Database Schema

```sql
CREATE TABLE audio_files (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    file_name VARCHAR(255) NOT NULL,
    original_file_name VARCHAR(255) NOT NULL,
    file_path VARCHAR(500) NOT NULL,
    file_url VARCHAR(500) NOT NULL,
    file_size_bytes BIGINT NOT NULL,
    content_type VARCHAR(100) NOT NULL,
    uploaded_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);
```

#### 3. Run the API

```bash
# Restore dependencies
dotnet restore

# Run the application
dotnet run

# Or with hot reload
dotnet watch run
```


## API Endpoints

Base URL: `http://localhost:5001/api/v1/audio`

### 1. Health Check

**Endpoint**: `GET /api/v1/audio/health`

**Description**: Check if the API is running

**Response**:
```json
{
  "status": "healthy",
  "timestamp": "2026-01-11T12:00:00Z",
  "service": "audio-processor-api"
}
```

---

### 2. Upload Audio File

**Endpoint**: `POST /api/v1/v1/audio/upload`

**Description**: Upload an audio file (MP3 or WAV)

**Content-Type**: `multipart/form-data`

**Request Body**:
| Field | Type | Required | Description |
|-------|------|----------|-------------|
| audioFile | File | Yes | Audio file (MP3/WAV, max 50MB) |

**Example (cURL)**:
```bash
curl -X POST "http://localhost:5001/api/v1/audio/upload" \
  -F "audioFile=@/path/to/audio.mp3"
```

**Example (PowerShell)**:
```powershell
$form = @{
    audioFile = Get-Item -Path "C:\path\to\audio.mp3"
}
Invoke-RestMethod -Uri "http://localhost:5001/api/v1/audio/upload" -Method Post -Form $form
```

**Success Response** (201 Created):
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "fileName": "audio_20260111_123045_a1b2c3d4.mp3",
  "originalFileName": "my-audio.mp3",
  "filePath": "/app/FileStore/audio_20260111_123045_a1b2c3d4.mp3",
  "fileUrl": "/filestore/audio_20260111_123045_a1b2c3d4.mp3",
  "fileSizeBytes": 2048576,
  "contentType": "audio/mpeg",
  "uploadedAt": "2026-01-11T12:30:45.123Z"
}
```

**Error Response** (400 Bad Request):
```json
{
  "error": "File size exceeds maximum allowed size of 50 MB"
}
```

---

### 3. Get Audio File Metadata

**Endpoint**: `GET /api/v1/audio/{id}`

**Description**: Retrieve metadata for a specific audio file

**Path Parameters**:
| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| id | UUID | Yes | Audio file identifier |

**Example**:
```bash
curl "http://localhost:5001/api/v1/audio/550e8400-e29b-41d4-a716-446655440000"
```

**Success Response** (200 OK):
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "fileName": "audio_20260111_123045_a1b2c3d4.mp3",
  "originalFileName": "my-audio.mp3",
  "filePath": "/app/FileStore/audio_20260111_123045_a1b2c3d4.mp3",
  "fileUrl": "/filestore/audio_20260111_123045_a1b2c3d4.mp3",
  "fileSizeBytes": 2048576,
  "contentType": "audio/mpeg",
  "uploadedAt": "2026-01-11T12:30:45.123Z"
}
```

**Error Response** (404 Not Found):
```json
{
  "error": "File not found"
}
```

---

### 4. List All Audio Files

**Endpoint**: `GET /api/v1/audio`

**Description**: Retrieve all audio files (ordered by upload date, newest first)

**Example**:
```bash
curl "http://localhost:5001/api/v1/audio"
```

**Success Response** (200 OK):
```json
[
  {
    "id": "550e8400-e29b-41d4-a716-446655440000",
    "fileName": "audio_20260111_123045_a1b2c3d4.mp3",
    "originalFileName": "my-audio.mp3",
    "fileUrl": "/filestore/audio_20260111_123045_a1b2c3d4.mp3",
    "fileSizeBytes": 2048576,
    "contentType": "audio/mpeg",
    "uploadedAt": "2026-01-11T12:30:45.123Z"
  },
  {
    "id": "660e8400-e29b-41d4-a716-446655440001",
    "fileName": "audio_20260111_120000_b2c3d4e5.wav",
    "originalFileName": "recording.wav",
    "fileUrl": "/filestore/audio_20260111_120000_b2c3d4e5.wav",
    "fileSizeBytes": 5242880,
    "contentType": "audio/wav",
    "uploadedAt": "2026-01-11T12:00:00.000Z"
  }
]
```

---

### 5. Download Audio File

**Endpoint**: `GET /api/v1/audio/{id}/download`

**Description**: Download the actual audio file

**Path Parameters**:
| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| id | UUID | Yes | Audio file identifier |

**Example**:
```bash
curl "http://localhost:5001/api/v1/audio/550e8400-e29b-41d4-a716-446655440000/download" \
  --output downloaded_audio.mp3
```

**Response**: Binary audio file with appropriate Content-Type header

---

### 6. Delete Audio File

**Endpoint**: `DELETE /api/v1/audio/{id}`

**Description**: Delete an audio file (both metadata and physical file)

**Path Parameters**:
| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| id | UUID | Yes | Audio file identifier |

**Example**:
```bash
curl -X DELETE "http://localhost:5001/api/v1/audio/550e8400-e29b-41d4-a716-446655440000"
```

**Success Response** (204 No Content): Empty response

**Error Response** (404 Not Found):
```json
{
  "error": "File not found"
}
```

### Components

#### 1. **AudioController**
- Handles HTTP requests
- Validates input
- Returns appropriate HTTP status codes
- Delegates business logic to services

#### 2. Services
- Implements business logic
- Validates file format and size
- Generates unique filenames
- Manages file system operations
- Handles database transactions
- Implements error handling and logging

#### 3. **AudioDbContext**
- Entity Framework Core context
- Manages database connections
- Configures entity mappings
- Handles migrations

#### 4. **AudioFile Model**
- Represents audio file metadata
- Maps to database table
- Includes validation attributes

### File Naming Convention

Generated filenames follow this pattern:
```
audio_{timestamp}_{guid}{extension}
```

Example: `audio_20260111_123045_a1b2c3d4e5f6.mp3`

This ensures:
- Unique filenames
- Chronological ordering
- Original extension preservation
- No filename conflicts

### Code Formatting

```bash
# Format code
dotnet format

# Check formatting
dotnet format --verify-no-changes
```

### Database Migrations

```bash
# Add new migration
dotnet ef migrations add MigrationName

# Apply migrations
dotnet ef database update

# Rollback migration
dotnet ef database update PreviousMigrationName

# Generate SQL script
dotnet ef migrations script
```

### Logging

Logs are written to console by default. Configure in `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft": "Warning",
      "AudioProcessorServer": "Debug"
    }
  }
}
```

### Validation Rules

**File Size**:
- Maximum: 50 MB (52,428,800 bytes)
- Minimum: 1 byte

**File Types**:
- `audio/mpeg` (MP3)
- `audio/wav` (WAV)
- `audio/wave` (WAV alternative)
- `audio/x-wav` (WAV alternative)

**Filename**:
- Must not be empty
- Extension must match content type

### Build and Run

```bash
# Build image
docker build -t audio-processor-api .

# Run container
docker run -p 5001:80 \
  -e ConnectionStrings__DefaultConnection="Host=host.docker.internal;Port=5432;Database=audioprocessor;Username=postgres;Password=audio123" \
  audio-processor-api
```


### File Upload Fails

1. Check FileStore directory exists and has write permissions
2. Verify file size is under 50MB
3. Confirm file type is MP3 or WAV
4. Check disk space availability

### Port Already in Use

Edit `Properties/launchSettings.json`:
```json
{
  "applicationUrl": "https://localhost:7002;http://localhost:5002"
}
```

### Swagger

![alt text](docs/imgs/image.png)

![alt text](docs/imgs/image-1.png)

![alt text](docs/imgs/image-2.png)