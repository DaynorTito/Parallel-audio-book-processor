import { Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface ValidationProgress {
  progress: number;
  message: string;
}

export interface ValidationResult {
  isValid: boolean;
  features: {
    duration: number;
    sampleRate: number;
    rms: number;
    zeroCrossingRate: number;
    spectralCentroid: number;
    energy: number;
    silenceRatio: number;
    dynamicRange: number;
    fundamentalFrequency: number;
  };
  detections: {
    voice: {
      isHumanVoice: boolean;
      probability: number;
      indicators: any;
    };
    music: {
      isMusic: boolean;
      probability: number;
      indicators: any;
    };
    noise: {
      hasNoise: boolean;
      indicators: any;
    };
    multipleSpeakers: {
      hasMultipleSpeakers: boolean;
      variation: number;
    };
    quality: {
      isGoodQuality: boolean;
      issues: string[];
    };
  };
  reasons: string[];
}

@Injectable({
  providedIn: 'root'
})
export class AudioValidationService {
  private worker: Worker | null = null;
  private validationSubject = new Subject<any>();

  initializeWorker(): void {
    if (!environment.features.useWebWorkers || typeof Worker === 'undefined') {
      console.log('Web Workers disabled or not supported');
      return;
    }

    if (!this.worker) {
      this.worker = new Worker('/audio-validation.worker.js');

      this.worker.onmessage = ({ data }) => {
        this.validationSubject.next(data);
      };

      this.worker.onerror = (error) => {
        this.validationSubject.next({
          type: 'VALIDATION_ERROR',
          error: error.message
        });
      };
    }
  }

  validateAudio(file: File): Observable<any> {
    const startTime = performance.now();

    return new Observable(observer => {
      if (!this.worker) {
        this.initializeWorker();
      }

      const reader = new FileReader();

      reader.onload = async (event) => {
        try {
          const arrayBuffer = event.target?.result as ArrayBuffer;
          const readTime = performance.now();

          const audioContext = new OfflineAudioContext(1, 44100 * 600, 44100);
          const audioBuffer = await audioContext.decodeAudioData(arrayBuffer);
          const decodeTime = performance.now();

          const channelData = audioBuffer.getChannelData(0);

          if (this.worker) {
            this.worker.postMessage({
              type: 'VALIDATE_AUDIO',
              channelData: channelData,
              sampleRate: audioBuffer.sampleRate,
              fileInfo: {
                name: file.name,
                size: file.size,
                type: file.type
              },
              startTime,
              readTime: readTime - startTime,
              decodeTime: decodeTime - readTime
            }, [channelData.buffer]);
          }
        } catch (error: any) {
          observer.error(new Error(`Failed to decode audio: ${error.message}`));
        }
      };

      reader.onerror = () => {
        observer.error(new Error('Failed to read audio file'));
      };

      const subscription = this.validationSubject.subscribe({
        next: (data) => {
          observer.next(data);

          if (data.type === 'VALIDATION_COMPLETE' || data.type === 'VALIDATION_ERROR') {
            observer.complete();
          }
        },
        error: (error) => {
          observer.error(error);
        }
      });

      reader.readAsArrayBuffer(file);

      return () => {
        subscription.unsubscribe();
      };
    });
  }

  terminateWorker(): void {
    if (this.worker) {
      this.worker.postMessage({ type: 'TERMINATE' });
      this.worker = null;
    }
  }
}