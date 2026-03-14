import { Component, Inject, OnDestroy, PLATFORM_ID } from '@angular/core';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { ToastService } from '../../../../shared/services/toast.service';
import { ValidationProgressComponent } from '../../../../shared/components/validation-progress/validation-progress.component';
import { AudioValidationService, ValidationResult } from '../../../../core/services/audio-validation.service';
import { AudioService } from '../../../../core/services/audio.service';
import { environment } from '../../../../../environments/environment';
import { SequentialAudioValidationService } from '../../../../core/services/sequential-audio-validation.service';
import { PerformanceMetricsService } from '../../../../core/services/performance-metrics.service';

@Component({
  selector: 'app-audio-upload',
  standalone: true,
  imports: [CommonModule, ValidationProgressComponent],
  templateUrl: './audio-upload.component.html',
})
export class AudioUploadComponent implements OnDestroy {
  selectedFile: File | null = null;
  isUploading = false;
  isValidating = false;
  validationProgress = 0;
  validationMessage = 'Starting validation...';
  validationResult: ValidationResult | null = null;
  currentMode: 'parallel' | 'sequential' = environment.mode;
  lastMetrics: any = null;

  constructor(
    private audioService: AudioService,
    private toastService: ToastService,
    private parallelValidationService: AudioValidationService,
    private sequentialValidationService: SequentialAudioValidationService,
    private metricsService: PerformanceMetricsService
  ) {
    if (this.currentMode === 'parallel') {
      this.parallelValidationService.initializeWorker();
    }
  }

  ngOnDestroy(): void {
    if (this.currentMode === 'parallel') {
      this.parallelValidationService.terminateWorker();
    }
  }

  toggleMode(): void {
    this.currentMode = this.currentMode === 'parallel' ? 'sequential' : 'parallel';

    if (this.currentMode === 'parallel') {
      this.parallelValidationService.initializeWorker();
      this.toastService.info('Switched to Parallel mode (Web Workers)');
    } else {
      this.parallelValidationService.terminateWorker();
      this.toastService.info('Switched to Sequential mode (Main Thread)');
    }

    this.clearFile();
  }

  onFileSelected(event: any): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.selectedFile = input.files[0];
      this.validationResult = null;
      this.lastMetrics = null;
      this.validateSelectedFile();
    }
  }

  validateSelectedFile(): void {
    if (!this.selectedFile) return;

    this.isValidating = true;
    this.validationProgress = 0;
    this.validationMessage = 'Starting validation...';

    const uiBlockStart = performance.now();

    if (this.currentMode === 'sequential') {
      this.metricsService.startUIBlockTracking();
    }

    const validationService = this.currentMode === 'parallel'
      ? this.parallelValidationService
      : this.sequentialValidationService;

    validationService.validateAudio(this.selectedFile).subscribe({
      next: (data) => {
        switch (data.type) {
          case 'VALIDATION_STARTED':
            this.toastService.info(`Validating ${data.fileName}...`);
            break;

          case 'VALIDATION_PROGRESS':
            this.validationProgress = data.progress;
            this.validationMessage = data.message;
            break;

          case 'VALIDATION_COMPLETE':
            this.isValidating = false;
            this.validationResult = data.result;

            const uiBlockedTime = this.currentMode === 'sequential'
              ? this.metricsService.stopUIBlockTracking()
              : 0;

            const metrics = {
              mode: this.currentMode,
              fileName: data.fileInfo.name,
              fileSize: data.fileInfo.size,
              totalTime: data.metrics?.totalTime || 0,
              readTime: data.metrics?.readTime,
              decodeTime: data.metrics?.decodeTime,
              featuresTime: data.metrics?.featuresTime,
              voiceAnalysisTime: data.metrics?.voiceAnalysisTime,
              noiseAnalysisTime: data.metrics?.noiseAnalysisTime,
              qualityCheckTime: data.metrics?.qualityCheckTime,
              uiBlockedTime,
              timestamp: Date.now()
            };

            this.lastMetrics = metrics;
            this.metricsService.recordMetrics(metrics);

            if (data.result.isValid) {
              this.toastService.success('Audio validated successfully! Ready to upload.');
            } else {
              this.toastService.error('Audio validation failed. Please check the requirements.');
            }
            break;

          case 'VALIDATION_ERROR':
            this.isValidating = false;
            if (this.currentMode === 'sequential') {
              this.metricsService.stopUIBlockTracking();
            }
            this.toastService.error(`Validation error: ${data.error}`);
            break;
        }
      },
      error: (error) => {
        this.isValidating = false;
        if (this.currentMode === 'sequential') {
          this.metricsService.stopUIBlockTracking();
        }
        this.toastService.error('Failed to validate audio file');
        console.error('Validation error:', error);
      }
    });
  }

  clearFile(): void {
    this.selectedFile = null;
    this.validationResult = null;
    this.validationProgress = 0;
    this.lastMetrics = null;
  }

  uploadFile(): void {
    if (!this.selectedFile || !this.validationResult?.isValid) return;

    this.isUploading = true;
    this.toastService.info('Uploading audiobook...');

    this.audioService.uploadAudio(this.selectedFile).subscribe({
      next: (response) => {
        this.toastService.success('Audiobook uploaded successfully!');
        this.selectedFile = null;
        this.validationResult = null;
        this.lastMetrics = null;
        this.isUploading = false;
        window.dispatchEvent(new CustomEvent('audioUploaded'));
      },
      error: (error) => {
        this.toastService.error('Failed to upload audiobook. Please try again.');
        this.isUploading = false;
      }
    });
  }

  showMetricsComparison(): void {
    this.metricsService.printComparison();
    this.toastService.info('Performance comparison printed to console');
  }

  clearMetrics(): void {
    this.metricsService.clearMetrics();
    this.lastMetrics = null;
    this.toastService.success('Metrics cleared');
  }

  formatFileSize(bytes: number): string {
    if (bytes === 0) return '0 Bytes';
    const k = 1024;
    const sizes = ['Bytes', 'KB', 'MB', 'GB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return Math.round(bytes / Math.pow(k, i) * 100) / 100 + ' ' + sizes[i];
  }
}