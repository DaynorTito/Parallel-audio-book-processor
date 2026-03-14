# Audio Processor: Sequential vs Parallel Implementation Report


There are changes made to the Audio Processor application to support two interchangeable processing modes: the original **parallel/asynchronous** implementation and a new **sequential** implementation introduced for comparison purposes. Both modes coexist in the codebase and can be switched via a configuration flag, without requiring code changes.


## Background: The Original Parallel Implementation

The application was originally built around a fully asynchronous and parallel architecture, both on the frontend (Angular) and the backend (.NET).

### Backend - Original Parallel Orchestrator

The original backend used the **Task Parallel Library (TPL)** to process audio files. When a file was uploaded, the orchestrator (`AudioProcessingOrchestrator`) would immediately spawn two independent tasks on separate thread pool threads:

- **Task 1**: Audio compression (converting and reducing the file size)
- **Task 2**: Speech-to-text transcription using a local Whisper model

Both tasks ran concurrently using `Task.WhenAll`, meaning the system would wait for both to finish before proceeding, but neither blocked the other. This is visible in the parallel logs:

```
[Task 1] Starting compression on thread 24
[Task 2] Starting transcription on thread 27
```

Both threads started at the same moment. Compression finished in 1299 ms, transcription finished in 4821 ms. The total wall-clock time was 4861 ms, because the longer task (transcription) was the bottleneck, but compression ran entirely inside that window without adding to the total time.

After processing, the compressed file was uploaded to MinIO object storage and the result was persisted to PostgreSQL.

Additionally, the parallel mode supported a **background processing mode**, where the API would return an immediate response (around 50 ms) by enqueuing the job into a `System.Threading.Channels` queue and letting a pool of 24 background worker threads handle the actual processing asynchronously. This completely decoupled the client response from the processing time.

### Frontend - Original Web Worker Implementation

On the Angular frontend, audio validation before upload was handled by a **Web Worker** (`audio-validation.worker.js`). The main thread would read and decode the audio file, then transfer the raw audio buffer data to the worker thread using the Transferable Objects API (zero-copy transfer). The worker would then independently perform:

- Feature extraction (RMS, zero-crossing rate, spectral analysis)
- Human voice detection
- Noise level detection
- Quality checks

Because all of this computation happened on a separate thread, the main JavaScript event loop remained completely free. The UI could render, animate, respond to clicks and scrolls, and update progress indicators throughout the entire validation process. The measured UI block time in parallel mode was **0 ms**.

---

## What Was Added: The Sequential Implementation

To create a meaningful comparison baseline and demonstrate the impact of parallelism on user experience and throughput, a full sequential implementation was built and integrated alongside the existing parallel one.

### Backend - Sequential Orchestrator

A new class, `SequentialAudioProcessingOrchestrator`, was created to replace the parallel one when the sequential flag is active. Instead of spawning concurrent tasks, this orchestrator executes each step one at a time, waiting for the previous step to fully complete before starting the next. The steps are:

1. **Step 1 - Compress**: The audio file is compressed. No other work happens during this time.
2. **Step 2 - Transcribe**: Only after compression is fully done, transcription begins.
3. **Step 3 - Upload**: Only after transcription is fully done, the file is uploaded to MinIO.

This is reflected clearly in the sequential logs:

```
Starting SEQUENTIAL audio processing for file: ShortPodcast (2).mp3
Step 1: Compressing audio file
  Compression completed in 661 ms
Step 2: Transcribing audio file
  Transcription completed in 4020 ms
Step 3: Uploading to MinIO
  SEQUENTIAL processing completed. Compression: 661 ms + Transcription: 4020 ms = Total: 4714 ms
```

The total is the arithmetic sum of every step. No overlap, no concurrency.

Background processing is disabled in sequential mode. The API thread is occupied for the entire duration of the request, meaning every concurrent user must wait in line.

### Frontend - Sequential Validation Service

A new `sequential-audio-validation.service.ts` was created to mirror the original `audio-validation.service.ts`, but without any Web Worker involvement. All processing runs directly on the main Angular thread using async/await:

```typescript
reader.onload = async (event) => {
  const audioBuffer = await audioContext.decodeAudioData(arrayBuffer);
  const features = this.extractAudioFeatures(channelData, sampleRate);
  const voiceDetection = this.detectHumanVoice(features);
  // all of this blocks the UI
};
```

Because JavaScript in browsers is single-threaded, every millisecond spent inside these functions is a millisecond where the browser cannot process user input or render frames. The measured UI block time in sequential mode was **4019.80 ms**, the entire duration of the validation.


## How the Mode Switch Works

### Backend Flag

The mode is controlled through the application configuration:

```json
{
  "ProcessingMode": {
    "Mode": "Sequential",
    "EnableBackgroundProcessing": false
  }
}
```

At startup, the application reads this flag and registers the appropriate orchestrator implementation in the dependency injection container. Setting `Mode` to `"Parallel"` registers `AudioProcessingOrchestrator`; setting it to `"Sequential"` registers `SequentialAudioProcessingOrchestrator`. No code changes are needed to switch.

The startup log confirms which mode is active:

```
Audio Processor - Processing Mode: Sequential
Background Processing: Enabled
Using SEQUENTIAL implementation (no parallelism)
```

### Frontend Flag

On the Angular side, the mode is controlled via the environment configuration file:

```typescript
// environment.development.ts
export const environment = {
  features: {
    useWebWorkers: true,  // set to false for sequential
  },
  mode: 'parallel' as 'parallel' | 'sequential'
};
```

The upload component reads this flag and instantiates either `AudioValidationService` (Web Worker-based) or `SequentialAudioValidationService` (main thread). A UI toggle button was also added to allow switching modes at runtime without restarting the application.


## Performance Comparison Based on  Logs

### Frontend Validation Metrics (Same file: ShortPodcast, 504.22 KB)

Both modes processed the exact same file. The `PerformanceMetricsService` recorded the following:

| Metric | Parallel Mode | Sequential Mode |
|---|---|---|
| Total Validation Time | 1882.80 ms | 4019.50 ms |
| Read Time | 4.60 ms | 5.60 ms |
| Decode Time | 42.90 ms | 46.70 ms |
| Features Extraction | 2264.30 ms | 1886.30 ms |
| Voice Analysis | 0.00 ms | 0.10 ms |
| Noise Detection | 0.00 ms | 2080.70 ms |
| Quality Check | 0.00 ms | 0.10 ms |
| **UI Blocked Time** | **0.00 ms** | **4019.80 ms** |

The most critical observation here is not the total time difference, but the **UI blocked time**. In parallel mode, the user can interact with the page normally during the entire validation. In sequential mode, the browser is completely unresponsive for over 4 seconds. During that window, clicks, scrolls, animations, and form interactions are all silently dropped by the browser.

Another notable detail: in parallel mode, noise detection and voice analysis show 0 ms because those operations happen entirely inside the worker thread and are not tracked on the main thread timeline. The worker reports them as part of the features extraction block. In sequential mode, noise detection alone accounts for 2080.70 ms of the total time, all of it blocking the main thread.


### Backend Processing Metrics (Same file: ShortPodcast, 516 KB)

#### Parallel Mode (from server logs)

| Step | Duration | Thread |
|---|---|---|
| Compression | 1299 ms | Thread 24 |
| Transcription | 4821 ms | Thread 27 |
| **Total wall-clock** | **4861 ms** | Both concurrent |
| Parallel efficiency | 20.57% | Transcription is bottleneck |

Both tasks started at the same moment on different threads. Compression completed roughly 3.5 seconds before transcription finished. The total time is essentially equal to the transcription time alone, because compression ran inside that window at no additional cost to the total duration.

The parallel efficiency of 20.57% reflects that compression (the shorter task) represents only about a fifth of the transcription time, so the time savings from parallelism are real but bounded by the dominant task.

#### Sequential Mode (from server logs, two runs)

| Step | Run 1 | Run 2 |
|---|---|---|
| Compression | 661 ms | 647 ms |
| Transcription | 4020 ms | 4588 ms |
| **Total** | **4714 ms** | **5268 ms** |

In sequential mode, the total is always the sum. There is no overlap. If transcription takes longer on a given run (as in Run 2, which took 4588 ms vs 4020 ms in Run 1), that variance directly impacts the user's total wait time with nothing to absorb it.

#### Side-by-Side Comparison

| Mode | Compression | Transcription | Total | API Thread Blocked |
|---|---|---|---|---|
| Parallel | 1299 ms | 4821 ms | 4861 ms | No (background workers) |
| Sequential Run 1 | 661 ms | 4020 ms | 4714 ms | Yes (entire duration) |
| Sequential Run 2 | 647 ms | 4588 ms | 5268 ms | Yes (entire duration) |

For this particular file size, the total processing time is similar between modes because transcription is CPU-bound and dominates regardless. The real difference becomes visible under concurrent load: in parallel mode, up to 8 requests can be processed simultaneously; in sequential mode, every request waits for the one before it to finish entirely.


## Summary of Changes Made

| Area | Original (Parallel) | Added (Sequential) |
|---|---|---|
| Backend orchestrator | `AudioProcessingOrchestrator` with `Task.WhenAll` | `SequentialAudioProcessingOrchestrator` with step-by-step await |
| Background processing | 24-worker channel-based queue | Disabled |
| Frontend validation | Web Worker offloads computation | Main thread handles all computation |
| UI responsiveness | Fully responsive (0 ms blocked) | Frozen for full validation duration |
| Mode switching | Config flag + UI toggle | Same mechanism, shared entry point |
| Metrics tracking | `PerformanceMetricsService` captures both | Same service, mode-aware logging |

The two implementations share the same services underneath: the same `AudioCompressionService`, `SpeechToTextService`, and `ObjectStorageService`. What changed is only the orchestration layer: how and when those services are called, and whether their work happens concurrently or in strict sequence.