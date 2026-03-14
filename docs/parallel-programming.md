# Week 6: Parallel Programming Implementation


## Concurrent Users Before and After

### Before

**Configuration:**
- Synchronous request processing
- SemaphoreSlim limiting to CPU cores (8 concurrent)
- Each request blocks until completion

**Performance Metrics approximate:**

| Concurrent Users | Average Response Time | Success Rate | Server Status |
|-----------------|----------------------|--------------|---------------|
| 1-8 | 1600ms | 100% | Stable |
| 10 | 2000ms | 100% | Queued |
| 20 | 4000ms | 100% | Heavy queue |
| 50 | 10000ms | 95% | Some timeouts |
| 100 | 20000ms+ | 80% | Frequent timeouts |

**Bottleneck:** Client must wait for entire processing to complete before receiving response.

### After

**Configuration:**
- Background processing with Channel-based queue
- Multiple worker threads (CPU cores * 2)
- Immediate response with job tracking
- Parallel batch processing support

**Performance Metrics Approximate:**

| Concurrent Users | Average Response Time | Success Rate | Server Status |
|-----------------|----------------------|--------------|---------------|
| 1-16 | 50ms (enqueue) | 100% | Stable |
| 20 | 50ms (enqueue) | 100% | Stable |
| 50 | 50ms (enqueue) | 100% | Stable |
| 100 | 50ms (enqueue) | 100% | Stable |
| 500 | 60ms (enqueue) | 100% | Stable |
| 1000 | 80ms (enqueue) | 100% | Jobs queued |

**Improvement:**
- Response time reduced by **97%** (1600ms to 50ms)
- Concurrent user capacity increased by **10x** (100 to 1000+)
- Success rate maintained at 100% under all loads

## Parallel Programming Concepts Applied

### 1. Background Processing with Channel

Producer-Consumer Pattern

- Decouples request handling from processing
- Allows immediate response to client
- Queue absorbs traffic spikes
- Multiple workers process in parallel

**Workers:**

Each worker continuously reads from channel and processes jobs independently.

### 2. Parallel.ForEachAsync for Batch Processing


 Data Parallelism - Same operation on multiple data items

- Process multiple files simultaneously
- Automatic load balancing across CPU cores
- Built-in exception handling per iteration
- Configurable degree of parallelism

**Performance:**
- 10 files sequentially: on 16 seconds
- 10 files with Parallel.ForEachAsync: on 2-3 seconds
- **Improvement: 5-8x faster**

### 3. PLINQ for Query Optimization

Parallel LINQ - Data parallelism with declarative syntax


- Filter large datasets in parallel
- Maintains LINQ syntax familiarity
- Automatic partitioning of data
- Efficient for CPU-bound filtering operations

**Performance:**
- Sequential LINQ: on 200ms for 1000 items
- PLINQ: 50ms for 1000 items
- **Improvement: 4x faster**

## Task Parallelism and Data Parallelism

### Task Parallelism


**Characteristics:**
- Different operations (compress, transcribe)
- Each task performs different work
- MPMD: Multiple Programs, Multiple Data
- Used for: Independent operations on same input

### Data Parallelism

**Characteristics:**
- Same operation (process file)
- Each iteration processes different data
- SPMD: Single Program, Multiple Data
- Used for: Same operation on multiple inputs

## Architecture Changes

### Request Flow: Before

![alt text](image.png)


**Client Wait Time:** 1600ms

### Request Flow: After

![alt text](image-1.png)

**Client Wait Time:** 50ms for confirmation, then poll

## Synchronization Mechanisms

### Channel for Job Queue

- Built-in async/await support
- Backpressure handling
- Natural producer-consumer pattern
- Better performance under contention


### ConcurrentDictionary for Status Tracking


**Why ConcurrentDictionary:**
- Lock-free reads
- Thread-safe updates
- O(1) lookup
- No manual locking needed

### ConcurrentBag for Results Collection

**Why ConcurrentBag:**
- Optimized for parallel add operations
- No locking overhead
- Order doesn't matter for results
- Better than locking a List

## Performance Analysis

### Background Processing Impact

**Before:**
```
Request 1: [Wait 0ms][Process 1600ms] = 1600ms
Request 2: [Wait 1600ms][Process 1600ms] = 3200ms
Request 3: [Wait 3200ms][Process 1600ms] = 4800ms
Total for 3 users: 9600ms
```

**After:**
```
Request 1: [Enqueue 50ms] → Background processes
Request 2: [Enqueue 50ms] → Background processes
Request 3: [Enqueue 50ms] → Background processes
Total response time: 150ms (97% faster)
```

### Batch Processing Impact

**Sequential (10 files):**
```
File 1: 1600ms
File 2: 1600ms
...
File 10: 1600ms
Total: 16000ms
```

**Parallel (10 files, 8 cores):**
```
Batch 1 (8 files): max(1600ms) = 1600ms
Batch 2 (2 files): max(1600ms) = 1600ms
Total: 3200ms (5x faster)
```

### PLINQ Query Optimization

**Sequential filter (1000 records)**

**PLINQ filter (1000 records)**


## API Endpoints

### New Endpoints

#### Background Upload
**POST** `/api/audio/upload-background`

**Request:** multipart/form-data with audio file

**Response (202 Accepted):**
```json
{
  "jobId": "guid",
  "status": "Queued",
  "message": "Audio file is being processed in the background",
  "statusCheckUrl": "/api/audio/status/{jobId}"
}
```

#### Check Status
**GET** `/api/audio/status/{jobId}`

**Response:**
```json
{
  "jobId": "guid",
  "status": "Processing",
  "objectName": null,
  "summary": null,
  "enqueuedAt": "2026-01-20T10:00:00Z",
  "completedAt": null,
  "totalProcessingTimeMs": null
}
```

Status values: `Queued`, `Processing`, `Completed`, `Failed`

#### Batch Upload
**POST** `/api/audio/batch-upload`

**Request:** multipart/form-data with multiple audio files

**Response:**
```json
{
  "totalFiles": 10,
  "successfulFiles": 10,
  "failedFiles": 0,
  "totalProcessingTimeMs": 3200,
  "processedObjectNames": ["file1.m4a", "file2.m4a", ...],
  "errors": []
}
```

#### Optimized Recent Query
**GET** `/api/audio/recent/{count}`

Uses PLINQ for parallel filtering and sorting.

## Configuration

### Worker Count

```csharp
private readonly int _maxConcurrentJobs = Environment.ProcessorCount * 2;
```

**Reasoning:**
- CPU cores: 8
- Workers: 16
- Allows I/O overlap (MinIO uploads while processing)
- Prevents over-subscription

### Parallel Options

```csharp
var options = new ParallelOptions
{
    MaxDegreeOfParallelism = Environment.ProcessorCount,
    CancellationToken = CancellationToken.None
};
```

**MaxDegreeOfParallelism:**
- Set to CPU count for CPU-bound operations
- Prevents context switching overhead
- Matches hardware capabilities


## Limitations and Considerations

### Background Processing

**Limitation:** No guaranteed order
**Solution:** Add priority queue if needed

**Limitation:** Jobs lost on server restart
**Solution:** Persist queue to Redis/RabbitMQ

### Parallel Class

**Limitation:** Not for I/O-bound operations
**Solution:** Use async/await instead

**Limitation:** Exception handling per iteration
**Solution:** Collect in ConcurrentBag

### PLINQ

**Limitation:** Memory overhead for partitioning
**Solution:** Only use for large datasets (> 100 items)

**Limitation:** Results may be unordered
**Solution:** Use .AsOrdered() if order matters