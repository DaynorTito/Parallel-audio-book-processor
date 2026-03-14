import { Component, Inject, OnDestroy, OnInit, PLATFORM_ID } from '@angular/core';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ToastService } from '../../../../shared/services/toast.service';
import { AudioFile } from '../../../../core/models/audio-file.model';
import {
  AudioService,
  AudioFilterType,
  AUDIO_FILTER_OPTIONS,
  DEFAULT_CUTOFF_HZ,
} from '../../../../core/services/audio.service';

interface ItemFilterState {
  /** Currently selected filter. Empty string means no filter (normal playback). */
  filter: AudioFilterType | '';
  /** Cutoff frequency in Hz. Only relevant when filter is not empty. */
  cutoffHz: number;
  /**
   * The URL that is actually bound to the <audio> src attribute.
   * Updated only when the user clicks "Apply" so the player is not reloaded
   * on every keystroke in the cutoff input.
   */
  appliedUrl: string;
}

@Component({
  selector: 'app-audio-list',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './audio-list.component.html'
})
export class AudioListComponent implements OnInit, OnDestroy {
  audioFiles: AudioFile[] = [];
  isLoading = false;

  expandedItems = new Set<string>();

  filterStateMap = new Map<string, ItemFilterState>();

  readonly filterOptions = AUDIO_FILTER_OPTIONS;
  readonly defaultCutoff = DEFAULT_CUTOFF_HZ;

  private isBrowser: boolean;

  constructor(
    private audioService: AudioService,
    private toastService: ToastService,
    @Inject(PLATFORM_ID) platformId: Object
  ) {
    this.isBrowser = isPlatformBrowser(platformId);
  }

  ngOnInit(): void {
    this.loadAudioFiles();
    if (this.isBrowser) {
      window.addEventListener('audioUploaded', this.onAudioUploaded);
    }
  }

  ngOnDestroy(): void {
    if (this.isBrowser) {
      window.removeEventListener('audioUploaded', this.onAudioUploaded);
    }
  }

  private onAudioUploaded = () => this.loadAudioFiles();


  loadAudioFiles(): void {
    this.isLoading = true;
    this.audioService.getAudioFiles().subscribe({
      next: (files) => {
        this.audioFiles = files;
        this.isLoading = false;
      },
      error: () => {
        this.toastService.error('Failed to load audio files');
        this.isLoading = false;
      }
    });
  }

  toggleItem(id: string): void {
    if (this.expandedItems.has(id)) {
      this.expandedItems.delete(id);
    } else {
      this.expandedItems.add(id);
      this.ensureFilterState(id);
    }
  }

  isExpanded(id: string): boolean {
    return this.expandedItems.has(id);
  }

  private ensureFilterState(id: string): void {
    if (this.filterStateMap.has(id)) return;
    const initialUrl = this.audioService.buildStreamUrl(id);
    this.filterStateMap.set(id, {
      filter: '',
      cutoffHz: DEFAULT_CUTOFF_HZ,
      appliedUrl: initialUrl,
    });
  }

  getFilterState(id: string): ItemFilterState {
    this.ensureFilterState(id);
    return this.filterStateMap.get(id)!;
    }

  onFilterChange(id: string, filter: AudioFilterType | ''): void {
    const state = this.getFilterState(id);
    state.filter = filter;
    if (!filter) {
      state.cutoffHz = DEFAULT_CUTOFF_HZ;
    }
  }

  applyFilter(id: string): void {
    const state = this.getFilterState(id);
    state.appliedUrl = this.audioService.buildStreamUrl(id, state.filter, state.cutoffHz);
  }

  hasPendingChange(id: string): boolean {
    const state = this.filterStateMap.get(id);
    if (!state) return false;
    const pendingUrl = this.audioService.buildStreamUrl(id, state.filter, state.cutoffHz);
    return pendingUrl !== state.appliedUrl;
  }

  filterLabel(id: string): string {
    const state = this.filterStateMap.get(id);
    if (!state || !state.filter) return 'Normal';
    return this.filterOptions.find(o => o.value === state.filter)?.label ?? state.filter;
  }

  downloadAudio(id: string, fileName: string): void {
    this.audioService.downloadAudioFile(id).subscribe({
      next: (blob) => {
        const url = window.URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        link.click();
        window.URL.revokeObjectURL(url);
        this.toastService.success('Download started');
      },
      error: () => this.toastService.error('Failed to download audio file')
    });
  }

  deleteAudio(id: string): void {
    if (!confirm('Are you sure you want to delete this audio file?')) return;

    this.audioService.deleteAudioFile(id).subscribe({
      next: () => {
        this.expandedItems.delete(id);
        this.filterStateMap.delete(id);
        this.toastService.success('Audio file deleted successfully');
        this.loadAudioFiles();
      },
      error: () => this.toastService.error('Failed to delete audio file')
    });
  }

  formatFileSize(bytes: number): string {
    if (bytes === 0) return '0 Bytes';
    const k = 1024;
    const sizes = ['Bytes', 'KB', 'MB', 'GB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return Math.round(bytes / Math.pow(k, i) * 100) / 100 + ' ' + sizes[i];
  }

  formatDate(dateString: string): string {
    const date = new Date(dateString);
    return date.toLocaleDateString() + ' ' + date.toLocaleTimeString();
  }
}
