# Audio Processor UI

Angular 19 application for uploading and managing audio files using parallel programming.

## Features

- Upload audio files with drag & drop support
- Real-time upload progress with spinner
- Toast notifications for user feedback
- Display list of uploaded audio files
- Download audio files
- Delete audio files
- View file metadata (size, content type, compression ratio, etc.)
- View transcription and summary when available

## Project Structure

```
src/app/
├── core/
│   ├── models/
│   └── services/
├── shared/
│   ├── components/
│   └── services/
└── features/
    └── .../
        └── components/
```

## Prerequisites

- Node.js (v18 or higher)
- npm (v9 or higher)
- Angular CLI 19.2

## Installation

1. Install dependencies:
```bash
npm install
```

2. Install Angular CLI globally (if not already installed):
```bash
npm install -g @angular/cli@19.2
```

## Development Server

Run the development server:
```bash
npm start
```

Navigate to `http://localhost:4200/`. The application will automatically reload if you change any of the source files.

## Configuration

The API endpoint is configured in `src/app/core/services/audio.service.ts`:
```typescript
private readonly apiUrl = 'http://localhost:5000/api/v1/Audio';
```

Update this URL to match your backend server location.

## Build

Build the project for production:
```bash
npm run build
```
Or:
```bash
ng serve
```

The build artifacts will be stored in the `dist/` directory.

## Tech Stack

- Angular 19.2
- TypeScript 5.7
- Tailwind CSS 3.4
- RxJS 7.8
- Standalone Components

## API Integration

The application integrates with the following API endpoints:

- `POST /api/v1/Audio/upload` - Upload audio file
- `GET /api/v1/Audio` - Get all audio files
- `GET /api/v1/Audio/{id}` - Get specific audio file
- `DELETE /api/v1/Audio/{id}` - Delete audio file
- `GET /api/v1/Audio/{id}/download` - Download audio file
- `GET /api/v1/Audio/health` - Health check