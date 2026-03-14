# Changelog — Week 7: Audio Filtering


A complete audio filtering system was implemented and integrated into the existing parallel processing pipeline. Changes spanned both the backend and frontend, adding four filter types, range-aware audio streaming, and an expandable UI for playing back processed audio.

---

## Backend

### `IObjectStorageService.cs` — Storage interface

Two new methods were added:

- **`GetObjectMetadataAsync`** — Issues a HEAD request to MinIO to retrieve file size and content type without transferring any audio bytes.
- **`StreamObjectRangeAsync`** — Accepts an optional `offset` and `length` to stream only the requested bytes from MinIO using `WithOffsetAndLength` on the MinIO args builder.

### `ObjectStorageService.cs` — Storage implementation

Both interface methods were implemented. The ranged and full-stream paths share the same copy-to-`MemoryStream` pattern, with `WithOffsetAndLength` applied conditionally.

### `AudioController.cs` — Streaming endpoints

`IObjectStorageService` and `AudioDbContext` were injected into the constructor. Three new endpoints were added:

- **`GET /{id}/stream`** — Streams the compressed/processed audio. Uses `enableRangeProcessing: true` so ASP.NET Core automatically handles `206 Partial Content` responses, `Content-Range` headers, and `416 Range Not Satisfiable` errors.
- **`GET /{id}/stream/filtered`** — Same flow but resolves `FilteredObjectName`. Returns `404` if no filter was applied.
- **`GET /{id}/stream/info`** — Returns an `AudioStreamInfo` DTO with both stream URLs, content types, sizes, and filter metadata. The frontend uses this to decide whether to render one or two audio players.

### `AudioStorageService.cs` — Database persistence

`CreateDatabaseRecordAsync` was fixed to correctly assign `FilteredObjectName`, `FilterType`, and `FilteringTimeMs` to the `AudioFile` entity before saving. Without this fix, the filtered streaming endpoint always returned `404` even when a filter had been applied. `DeleteAudioFileAsync` was also updated to delete the filtered object from MinIO alongside the compressed one.

### `AudioFilterService.cs` — Filter service (new)

Four filter types were implemented:

| Filter | Domain | Algorithm | Typical Use |
|--------|--------|-----------|-------------|
| Low-Pass | Time | First-order IIR | Remove hiss, high-frequency noise |
| High-Pass | Time | First-order IIR | Remove rumble, AC hum |
| Low-Pass FFT | Frequency | FFT + bin zeroing | Precise frequency control |
| High-Pass FFT | Frequency | FFT + bin zeroing | High-quality audio production |

Time-domain filters have O(n) complexity and are faster (~25 ms for a 3 MB file). FFT filters have O(n log n) complexity but use `Parallel.For` to distribute array operations across CPU cores.

### Database changes

Three columns were added to the `audio_files` table:

```sql
ALTER TABLE audio_files ADD COLUMN filtered_object_name VARCHAR(500);
ALTER TABLE audio_files ADD COLUMN filter_type VARCHAR(50);
ALTER TABLE audio_files ADD COLUMN filtering_time_ms DOUBLE PRECISION DEFAULT 0;
```

---

## Frontend (Angular)

### `audio.service.ts` — Audio service

The `AudioStreamInfo` interface was added to match the backend response shape. Three new methods were added:

- **`getStreamInfo(id)`** — Calls `/stream/info` to retrieve stream metadata.
- **`getStreamUrl(id)`** — Returns the full URL for the original/compressed audio stream.
- **`getFilteredStreamUrl(id)`** — Returns the URL for the filtered audio stream.

The browser's native `<audio>` element sends `Range` headers automatically, so the backend responds with `206 Partial Content` without any extra client-side logic.

### `audio-list.component.ts` — List component

Three data structures were added to drive the expand/collapse behavior:

- **`expandedItems`** — A `Set` tracking which rows are open. Multiple rows can be open simultaneously.
- **`streamInfoMap`** — A `Map` caching stream info per audio ID.
- **`loadingStreamInfo`** — A `Set` indicating which rows are currently fetching data.

`toggleItem()` opens or closes a row. On first open, `ensureStreamInfo()` fetches `/stream/info` once and caches the result for subsequent expansions.

### `audio-list.component.html` — Template

The collapsed row now shows only Name, File Size, and Uploaded At, with a chevron icon that rotates 180° when expanded.

The expanded panel has three states:

1. **Loading** — Spinner while stream info is being fetched.
2. **Error** — Error message if the request fails.
3. **Ready** — Two `<audio controls>` players: one for the original/compressed stream and one for the filtered stream (only rendered when `hasFilteredVersion` is `true`).

The `preload="none"` attribute on both `<audio>` elements prevents any audio data from being fetched until the user presses play. Download and Delete actions were moved into the expanded panel to keep the collapsed row uncluttered.

---

## Performance Improvements

Filtering was integrated as a third parallel task alongside compression and transcription:


This is a ~33% improvement over sequential processing (2425ms) and raises CPU utilization from 25% to 75–100% during FFT filtering.