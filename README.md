# Audio Processor - Parallelized and Asynchronous


A comprehensive client-server system for processing audio files, featuring functions such as compression, summarization, validation, application of high-pass and low-pass filters, real-time playback using streams, client-side validation using Web Workers to ensure the UI does not freeze, and display of metadata, summaries, and information about uploaded audio files. Utilizing libraries such as TPL, asynchronous concepts, and parallelism to ensure an optimized system that makes maximum use of resources such as the computer’s CPU.

## Project Overview

This project includes concepts in concurrent programming, asynchronous processing, and full-stack development. The system handles audio file processing with the following capabilities:

- **Audio File Compression** - Reduce file sizes using FFmpeg
- **Audio Summarization** - Convert speech to text and extract summaries
- **Audio File Validation** - Domain-specific audio validation
- **Audio Filtering** - Apply various audio filters
- **Audio Stream Playback** - Handle real-time audio streaming

## Technology Stack

### Backend
- **Language**: C# (.NET 8)
- **Database**: PostgreSQL 14
- **ORM**: Entity Framework Core
- **Code Quality**: Roslyn Analyzer, CSharpier
- **File sistem**: MiniO
-  **IA Model**: Whisper

### Frontend
- **Language**: TypeScript
- **Framework**: Angular 19
- **Code Quality**: ESLint, Prettier

### Infrastructure
- **Containerization**: Docker & Docker Compose
- **Database**: PostgreSQL 14
- **Reverse Proxy**: Nginx (production)

## Quick Start




### Prerequisites

- Docker Desktop installed ([Download here](https://www.docker.com/products/docker-desktop)
- Node.js 18+ (for frontend development)
- .NET 8 SDK (for backend development)

You can start project using docker with followig command:

### One-Command Startup

```bash
# Clone the repository
git clone
cd project

# Start all services with Docker Compose
docker-compose up --d

# The services will be available at:
# - Backend API: http://localhost:5001
# - Swagger API: http://localhost:5001/swagger/index.html
# - Frontend: http://localhost:4200
# - PostgreSQL: localhost:5432
```

### Manual Setup

#### 1. Start Backend BD MiniOI

```bash
docker-compose up -d
```

#### 3. Start Frontend

```bash
cd audio-processor-client
npm install
ng serve
```

### Stopping Services

```bash
# Stop all services
docker-compose down

# Stop and remove volumes (clean database)
docker-compose down -v
```

## Project Structure

```
audio-processor/
├── AudioProcessorServer/          # Backend C# API
│   ├── Controllers/               # API endpoints
│   ├── Services/                  # Business logic
│   ├── Models/                    # Data models
│   ├── Data/                      # Database context
│   ├── FileStore/                 # Uploaded audio files
│   ├── Dockerfile                 # Backend container config
│   └── README.md                  # Backend documentation
│
├── audio-processor-client/        # Frontend Angular app
│   ├── src/
│   │   ├── app/                   # Angular components
│   │   ├── services/              # API services
│   │   └── models/                # TypeScript interfaces
│   ├── Dockerfile                 # Frontend container config
│   └── README.md                  # Frontend documentation
│
├── docker-compose.yml             # Multi-container orchestration
├── .gitignore                     # Git ignore rules
└── README.md                      # This file
```

## Configuration

### Environment Variables

### Database Connection String

Backend (`appsettings.json`):
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=audioprocessor;Username=postgres;Password=audio123"
  }
}
```

### API docs
- **Swagger UI**: http://localhost:5001/swagger

## API Documentation

Full API documentation is available at:
- **Swagger UI**: http://localhost:5001/swagger (when running)
- **Backend README**: [AudioProcessorServer/README.md](AudioProcessorServer/README.md)

### Quick API Reference

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/v1/audio/upload` | Upload audio file |
| GET | `/api/v1/audio` | List all audio files |
| GET | `/api/v1/audio/{id}` | Get audio metadata |
| GET | `/api/v1/audio/{id}/download` | Download audio file |
| DELETE | `/api/v1/audio/{id}` | Delete audio file |

### Database Migrations

```bash
cd AudioProcessorServer
dotnet ef migrations add MigrationName
dotnet ef database update
```

# Audio Processor

A full-stack audiobook validation and processing platform built with Angular 19 on the frontend and ASP.NET Core on the backend. The system validates uploaded audio files against a set of narration quality criteria, stores them in object storage, streams them on demand with optional real-time DSP filtering, and generates AI-powered transcriptions and summaries.

---

## Architecture Overview

```
Angular 19 (SPA)
    |
    |-- Audio Validation (Web Worker / Main Thread)
    |-- Audio Upload (REST multipart)
    |-- Audio List with Inline Streaming Player
    |
    v
ASP.NET Core API
    |
    |-- Audio Controller (upload, stream, delete, health)
    |-- Audio Processing Service (transcription, summary)
    |-- Audio Filter Service (DSP: IIR and FFT filters)
    |-- Audio Storage Service (MinIO object storage)
    |
    v
MinIO (S3-compatible object storage)
```

---

## Features

### Audio Upload and Validation

Before an audio file reaches the server it goes through a multi-stage client-side validation pipeline. The pipeline analyses the raw PCM data of the file in the browser and rejects files that do not meet audiobook narration standards.

Validation checks performed on every upload:

- Duration within accepted bounds (minimum 10 seconds, maximum 2 hours)
- Sample rate at or above 22050 Hz
- RMS amplitude within safe range to detect silence or clipping
- Silence ratio within acceptable limits
- Human voice detection based on fundamental frequency estimation and spectral centroid analysis
- Background music detection using zero crossing rate and energy patterns
- Environmental noise detection based on energy irregularity and zero crossing thresholds
- Multiple speaker detection using per-chunk pitch variation measured by coefficient of variation
- Overall audio quality scoring combining all of the above indicators

The user receives real-time progress updates as each stage completes. If validation fails, the specific reasons are displayed so the user knows exactly what needs to be corrected before re-uploading.

### Web Worker Parallel Validation vs Sequential Validation

The validation pipeline can run in two modes toggled at runtime from the upload panel:

**Parallel mode (Web Workers)**

All DSP computations run inside a dedicated Web Worker thread. Because JavaScript is single-threaded, heavy computations running on the main thread freeze the UI, drop animation frames, and make the entire page unresponsive for the duration of the work. Moving the computation to a Worker means the browser rendering pipeline and all user interactions continue uninterrupted while validation runs. The progress bar animates smoothly and the rest of the application remains fully usable. This is the default and recommended mode.

**Sequential mode (Main Thread)**

The same validation logic runs directly on the main thread. The UI freezes for the duration of the computation. This mode exists solely for performance benchmarking so developers can quantify the concrete impact of the Web Worker architecture. The component measures and displays how many milliseconds the UI was blocked in each run.

The performance metrics service records total time, per-stage time breakdowns (read, decode, feature extraction, voice analysis, noise detection, quality check), and UI blocked time for every validation run. A comparison table can be printed to the browser console at any point showing averages across all parallel and sequential runs collected in the session.

### Audio Streaming with Real-Time DSP Filtering

Once uploaded, every audio file can be played back directly in the browser through a streaming endpoint. The player supports five playback modes selectable from pill buttons in the expanded item panel:

**Normal**
The raw compressed audio is fetched from MinIO and streamed directly to the client with no processing. The browser native audio element negotiates byte ranges automatically. The server responds with HTTP 206 Partial Content, enabling seeking and efficient partial downloads without downloading the full file.

**Low Pass (time domain)**
A first-order Infinite Impulse Response filter attenuates frequencies above the selected cutoff and passes frequencies below it. Implemented as a recursive difference equation where each output sample is a weighted combination of the current input sample and the previous output sample. Produces a gradual 6 dB per octave roll-off. Useful for softening harsh sibilant sounds in narration. The recursive dependency between samples means this stage is inherently sequential and cannot be parallelised.

**High Pass (time domain)**
The inverse of Low Pass. Attenuates frequencies below the cutoff and passes frequencies above it. Useful for removing low-frequency background noise such as electrical hum, air conditioning rumble, or microphone stand vibration. Shares the same sequential sample dependency as Low Pass.

**Low Pass FFT (frequency domain)**
Implements the same low-pass frequency response but through the frequency domain using a Fast Fourier Transform. The audio is divided into independent frames. Each frame is transformed to the frequency domain, all frequency bins above the cutoff are set to zero, and the inverse FFT converts the frame back to the time domain. Produces a significantly steeper and more precise cutoff compared to the IIR version at the cost of higher computational load. Because each frame is completely independent of all others, the server processes frames in parallel using Parallel.For across the .NET ThreadPool, distributing the work across all available CPU cores.

**High Pass FFT (frequency domain)**
Same frame-based FFT approach as Low Pass FFT but frequency bins below the cutoff are zeroed rather than bins above. Combines a sharp frequency response with parallel frame processing on the server.

The cutoff frequency is configurable by the user in Hz across the range 20 to 20000. Changing the filter type or cutoff value shows an unsaved-changes indicator next to the player. The audio element only reloads when the user explicitly clicks Apply, which prevents the browser from aborting and restarting the HTTP stream on every UI interaction before the user is ready.

All filtered streams support Range requests and respond with HTTP 206, so seeking works correctly even when a DSP filter is active.

### AI Transcription and Summary

After upload the server passes the audio through a transcription model to produce a full text transcript, then passes the transcript to a language model to generate a concise summary. Both outputs are stored alongside the audio metadata and displayed in the expanded detail panel of each list item.

### Audio List with Expandable Detail Panels

The audio list presents a compact collapsed view showing only the file name, file size, and upload date. Clicking any row expands it inline without navigation to reveal:

- Full metadata including content type, compression ratio, and server processing time
- AI-generated summary
- Full transcription text
- The streaming audio player with filter controls
- Download and delete actions

Multiple rows can be expanded simultaneously. Each expanded panel is independent. Stream state, filter selection, and cutoff value are tracked per item. Subsequent opens of the same row reuse cached state and do not trigger additional network requests.

---

## Where Asynchronous and Parallel Programming Apply

### Frontend

| Location | Technique | Purpose |
| --- | --- | --- |
| Audio file reading | FileReader with async event callback | Non-blocking read of potentially large binary files from disk |
| Audio decoding | OfflineAudioContext.decodeAudioData (Promise) | CPU-bound browser-managed decoding; async call keeps it non-blocking |
| Validation DSP | Web Worker | Moves all heavy computation off the main thread; preserves UI responsiveness |
| Worker message bus | RxJS Subject bridging postMessage events | Turns raw worker message events into a typed cancellable Observable stream |
| All HTTP calls | RxJS Observable with catchError | Non-blocking network I/O; composable, cancellable, and consistently error-handled |

### Backend

| Location | Technique | Purpose |
| --- | --- | --- |
| MinIO file download | async/await (DownloadToTempFileAsync) | Network I/O; frees the request thread while bytes transfer over the network |
| Filtered result read-back | async/await (ReadAndDeleteTempFileAsync) | Disk I/O should never block a thread pool thread |
| FFT filter frame processing | Parallel.For over ThreadPool threads | Each frame is data-independent; CPU-bound work distributed across all CPU cores |
| ASP.NET controller actions | async throughout | Kestrel can serve other concurrent requests while this one awaits I/O |
| Partial content delivery | EnableRangeProcessing on FileStreamResult | ASP.NET Core handles Range header, 206 response, Content-Range, and 416 natively |

The IIR filters (time-domain Low Pass and High Pass) cannot be parallelised because each output sample has a hard data dependency on the previous output sample. Attempting parallel execution would produce incorrect audio.

---

## Technology Stack

**Frontend**

- Angular 19 with standalone components and the new control flow syntax
- Tailwind CSS 4
- RxJS 7
- Web Workers API for off-thread audio validation
- Web Audio API (OfflineAudioContext) for in-browser PCM decoding
- Angular SSR for server-side rendering support
- FormsModule for two-way binding on filter controls

**Backend**

- ASP.NET Core hosted on Kestrel
- NAudio for DSP operations and audio file I/O
- MinIO .NET SDK for S3-compatible object storage
- EnableRangeProcessing for standards-compliant HTTP 206 partial content streaming

---

## API Reference

| Method | Path | Description |
| --- | --- | --- |
| GET | /api/v1/Audio | List all uploaded audio file records |
| POST | /api/v1/Audio/upload | Upload a new audio file (multipart/form-data) |
| GET | /api/v1/Audio/{id} | Get metadata for a single file |
| DELETE | /api/v1/Audio/{id} | Delete a file record and its stored object |
| GET | /api/v1/Audio/{id}/download | Download the original file as an attachment |
| GET | /api/v1/Audio/{id}/stream | Stream audio, supports Range and 206 |
| GET | /api/v1/Audio/{id}/stream?filter=X | Stream with real-time DSP filter |
| GET | /api/v1/Audio/{id}/stream?filter=X&cutoff=Y | Stream with filter and custom cutoff frequency in Hz |
| GET | /api/v1/Audio/health | Health check endpoint |

Accepted filter values: LowPass, HighPass, LowPass_FFT, HighPass_FFT

Default cutoff when the parameter is omitted: 1000 Hz

The server returns 400 Bad Request immediately if the filter parameter is present but not one of the four accepted values, before any I/O begins.

---

## Known Limitations and Potential Improvements

**Filter latency on large files**

When a filter is applied the server downloads the full file from MinIO, runs the complete DSP pipeline, loads the result into a MemoryStream, and only then begins streaming to the client. For large files this introduces several seconds of delay before the first audio byte is delivered. A streaming DSP pipeline that processes and sends frames incrementally as they are computed would eliminate this initial delay entirely.

**IIR filters still require a temp file**

The IIR filters process samples one at a time in order and could operate directly on the MinIO download stream without writing to disk. Only the FFT filters require buffering a full frame and could reasonably justify the temp file approach. Removing the disk write step for IIR filters would reduce per-request latency by the cost of one full write and one full read of the audio file.

**No filter result caching**

Every filtered stream request re-runs the full DSP pipeline from scratch even if an identical request was made seconds earlier. An in-memory or distributed cache keyed on file ID, filter type, and cutoff frequency would eliminate redundant computation for repeated playback of the same filtered audio.

**Shared validation Subject in AudioValidationService**

The RxJS Subject that bridges Web Worker messages to the component Observable is a single instance shared across all calls to validateAudio on the service. If two validations were triggered concurrently their messages would be interleaved on the same stream producing incorrect results. Each call to validateAudio should create and own its own Subject instance scoped to that single validation lifetime.

**OfflineAudioContext buffer over-allocation**

The validation service pre-allocates an OfflineAudioContext configured for 600 seconds of audio at 44100 Hz regardless of the actual file being validated. For a 30-second file this allocates twenty times more memory than needed. The buffer length should be estimated from the file size and format before decoding begins, or derived from a lightweight metadata read of the audio header.


## Screenshots

### Upload an audio file from Swagger doc:
![alt text](docs/img-readme/image.png)

![alt text](docs/img-readme/image-1.png)

### Get transcription and Summary using a tiny-localy IA model:

![alt text](docs/img-readme/image-2.png)

### UI Implementation Upload Audio files, notifications:

- Upload Audio Using Drag and Drop:

![alt text](docs/img-readme/image-3.png)

![alt text](docs/img-readme/image-4.png)

- Load Spinner:

![alt text](docs/img-readme/image-5.png)

- Toast notifications, Success feedback (green), Error feedback (red), Informational messages (blue), Auto-dismiss after 5 seconds

![alt text](docs/img-readme/image-6.png)

![alt text](docs/img-readme/image-7.png)

### Audio List:
Displays all uploaded audio files, Detailed information:File sizeFile typeUpload dateCompression ratioTranscription and summary when availableDownload and delete buttonsRefresh buttonAuto-refresh when new files are uploaded.

![alt text](docs/img-readme/image-8.png)

![alt text](docs/img-readme/image-9.png)

## Backgrund Implementation:

Background ProcessingChannel-based job queue with multiple workersImmediate client responseParallel Batch ProcessingParallel.ForEachAsync for processing multiple filesConfigurable degree of parallelismPLINQ Query Optimization.AsParallel() for large dataset filteringMaintains LINQ declarative syntax

![alt text](docs/img-readme/image-10.png)

![alt text](docs/img-readme/image-11.png)

![alt text](docs/img-readme/image-12.png)

![alt text](docs/img-readme/image-13.png)

![alt text](docs/img-readme/image-14.png)

![alt text](docs/img-readme/image-15.png)

### Validation Audio from client side using web worker:

![alt text](docs/img-readme/image-16.png)

### Metricts to compare between Parallel and Sequencial processing:

![alt text](docs/img-readme/image-17.png)

### Streaming audio files, apply some High Pass and Low Pass Audio Filters:

![alt text](docs/img-readme/image-18.png)

![alt text](docs/img-readme/image-19.png)

