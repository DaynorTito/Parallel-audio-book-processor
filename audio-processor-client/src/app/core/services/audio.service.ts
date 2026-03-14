import { Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { AudioFile } from '../models/audio-file.model';
import { environment } from '../../../environments/environment.development';

export type AudioFilterType = 'LowPass' | 'HighPass' | 'LowPass_FFT' | 'HighPass_FFT';

export const AUDIO_FILTER_OPTIONS: { value: AudioFilterType | ''; label: string }[] = [
  { value: '',             label: 'Normal'        },
  { value: 'LowPass',     label: 'Low Pass'      },
  { value: 'HighPass',    label: 'High Pass'     },
  { value: 'LowPass_FFT', label: 'Low Pass FFT'  },
  { value: 'HighPass_FFT',label: 'High Pass FFT' },
];

export const DEFAULT_CUTOFF_HZ = 1000;

@Injectable({
  providedIn: 'root'
})
export class AudioService {
  private readonly apiUrl = `${environment.apiUrl}/Audio`;

  constructor(private http: HttpClient) {}

  uploadAudio(file: File): Observable<AudioFile> {
    const formData = new FormData();
    formData.append('audioFile', file);
    return this.http.post<AudioFile>(`${this.apiUrl}/upload`, formData)
      .pipe(catchError(this.handleError));
  }

  getAudioFiles(): Observable<AudioFile[]> {
    return this.http.get<AudioFile[]>(this.apiUrl)
      .pipe(catchError(this.handleError));
  }

  getAudioFile(id: string): Observable<AudioFile> {
    return this.http.get<AudioFile>(`${this.apiUrl}/${id}`)
      .pipe(catchError(this.handleError));
  }

  deleteAudioFile(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`)
      .pipe(catchError(this.handleError));
  }

  downloadAudioFile(id: string): Observable<Blob> {
    return this.http.get(`${this.apiUrl}/${id}/download`, { responseType: 'blob' })
      .pipe(catchError(this.handleError));
  }

  /**
   * Builds the stream URL for a given audio id.
   *
   * When no filter is provided the endpoint streams the raw audio and the
   * browser <audio> element negotiates byte ranges automatically
   * (Range header -> 206 Partial Content).
   *
   * When a filter is specified the server applies real-time DSP before
   * streaming, also with full Range / 206 support.
   *
   * Examples:
   *   buildStreamUrl('abc')                          -> /audio/abc/stream
   *   buildStreamUrl('abc', 'LowPass')               -> /audio/abc/stream?filter=LowPass&cutoff=1000
   *   buildStreamUrl('abc', 'HighPass', 300)         -> /audio/abc/stream?filter=HighPass&cutoff=300
   *   buildStreamUrl('abc', 'LowPass_FFT', 2000)     -> /audio/abc/stream?filter=LowPass_FFT&cutoff=2000
   */
  buildStreamUrl(
    id: string,
    filter?: AudioFilterType | '',
    cutoffHz: number = DEFAULT_CUTOFF_HZ
  ): string {
    const base = `${this.apiUrl}/${id}/stream`;
    if (!filter) {
      return base;
    }
    return `${base}?filter=${encodeURIComponent(filter)}&cutoff=${cutoffHz}`;
  }

  checkHealth(): Observable<any> {
    return this.http.get(`${this.apiUrl}/health`)
      .pipe(catchError(this.handleError));
  }

  private handleError(error: HttpErrorResponse) {
    let errorMessage = 'An error occurred';
    if (error.error instanceof ErrorEvent) {
      errorMessage = `Error: ${error.error.message}`;
    } else {
      errorMessage = `Error Code: ${error.status}\nMessage: ${error.message}`;
    }
    return throwError(() => new Error(errorMessage));
  }
}