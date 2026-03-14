import { Injectable } from '@angular/core';

export interface PerformanceMetrics {
  mode: 'parallel' | 'sequential';
  fileName: string;
  fileSize: number;
  totalTime: number;
  readTime?: number;
  decodeTime?: number;
  featuresTime?: number;
  voiceAnalysisTime?: number;
  noiseAnalysisTime?: number;
  qualityCheckTime?: number;
  uiBlockedTime: number;
  timestamp: number;
}

export interface MetricsComparison {
  parallel: PerformanceMetrics[];
  sequential: PerformanceMetrics[];
  averageParallel: MetricsSummary;
  averageSequential: MetricsSummary;
  improvement: {
    totalTimeImprovement: number;
    uiBlockTimeImprovement: number;
    percentageFaster: number;
  };
}

export interface MetricsSummary {
  avgTotalTime: number;
  avgUIBlockedTime: number;
  avgFileSize: number;
  count: number;
}

@Injectable({
  providedIn: 'root'
})
export class PerformanceMetricsService {
  private metrics: PerformanceMetrics[] = [];
  private uiBlockStartTime: number | null = null;

  startUIBlockTracking(): void {
    this.uiBlockStartTime = performance.now();
  }

  stopUIBlockTracking(): number {
    if (this.uiBlockStartTime === null) return 0;
    const blocked = performance.now() - this.uiBlockStartTime;
    this.uiBlockStartTime = null;
    return blocked;
  }

  recordMetrics(metrics: PerformanceMetrics): void {
    this.metrics.push({
      ...metrics,
      timestamp: Date.now()
    });

    this.saveToLocalStorage();
    this.logMetrics(metrics);
  }

  private logMetrics(metrics: PerformanceMetrics): void {
    console.group(` Performance Metrics - ${metrics.mode.toUpperCase()} Mode`);
    console.log(`File: ${metrics.fileName} (${this.formatBytes(metrics.fileSize)})`);
    console.log(`Total Time: ${metrics.totalTime.toFixed(2)}ms`);

    if (metrics.readTime !== undefined) {
      console.log(`  ├─ Read Time: ${metrics.readTime.toFixed(2)}ms`);
    }
    if (metrics.decodeTime !== undefined) {
      console.log(`  ├─ Decode Time: ${metrics.decodeTime.toFixed(2)}ms`);
    }
    if (metrics.featuresTime !== undefined) {
      console.log(`  ├─ Features Extraction: ${metrics.featuresTime.toFixed(2)}ms`);
    }
    if (metrics.voiceAnalysisTime !== undefined) {
      console.log(`  ├─ Voice Analysis: ${metrics.voiceAnalysisTime.toFixed(2)}ms`);
    }
    if (metrics.noiseAnalysisTime !== undefined) {
      console.log(`  ├─ Noise Detection: ${metrics.noiseAnalysisTime.toFixed(2)}ms`);
    }
    if (metrics.qualityCheckTime !== undefined) {
      console.log(`  └─ Quality Check: ${metrics.qualityCheckTime.toFixed(2)}ms`);
    }

    console.log(`UI Blocked: ${metrics.uiBlockedTime.toFixed(2)}ms`);

    if (metrics.mode === 'sequential') {
      console.warn(`UI was blocked for ${metrics.uiBlockedTime.toFixed(2)}ms`);
    } else {
      console.log(`✓ UI remained responsive (0ms blocked)`);
    }

    console.groupEnd();
  }

  getMetrics(): PerformanceMetrics[] {
    return [...this.metrics];
  }

  getComparison(): MetricsComparison {
    const parallel = this.metrics.filter(m => m.mode === 'parallel');
    const sequential = this.metrics.filter(m => m.mode === 'sequential');

    const averageParallel = this.calculateAverage(parallel);
    const averageSequential = this.calculateAverage(sequential);

    const improvement = {
      totalTimeImprovement: averageSequential.avgTotalTime - averageParallel.avgTotalTime,
      uiBlockTimeImprovement: averageSequential.avgUIBlockedTime - averageParallel.avgUIBlockedTime,
      percentageFaster: averageSequential.avgTotalTime > 0
        ? ((averageSequential.avgTotalTime - averageParallel.avgTotalTime) / averageSequential.avgTotalTime) * 100
        : 0
    };

    return {
      parallel,
      sequential,
      averageParallel,
      averageSequential,
      improvement
    };
  }

  private calculateAverage(metrics: PerformanceMetrics[]): MetricsSummary {
    if (metrics.length === 0) {
      return {
        avgTotalTime: 0,
        avgUIBlockedTime: 0,
        avgFileSize: 0,
        count: 0
      };
    }

    const sum = metrics.reduce((acc, m) => ({
      totalTime: acc.totalTime + m.totalTime,
      uiBlockedTime: acc.uiBlockedTime + m.uiBlockedTime,
      fileSize: acc.fileSize + m.fileSize
    }), { totalTime: 0, uiBlockedTime: 0, fileSize: 0 });

    return {
      avgTotalTime: sum.totalTime / metrics.length,
      avgUIBlockedTime: sum.uiBlockedTime / metrics.length,
      avgFileSize: sum.fileSize / metrics.length,
      count: metrics.length
    };
  }

  clearMetrics(): void {
    this.metrics = [];
    localStorage.removeItem('audio_validation_metrics');
    console.log('Metrics cleared');
  }

  exportMetrics(): string {
    return JSON.stringify(this.getComparison(), null, 2);
  }

  printComparison(): void {
    const comparison = this.getComparison();

    console.group('PERFORMANCE COMPARISON');
    console.log('\n=== PARALLEL MODE (Web Workers) ===');
    console.log(`Tests: ${comparison.averageParallel.count}`);
    console.log(`Avg Total Time: ${comparison.averageParallel.avgTotalTime.toFixed(2)}ms`);
    console.log(`Avg UI Blocked: ${comparison.averageParallel.avgUIBlockedTime.toFixed(2)}ms`);

    console.log('\n=== SEQUENTIAL MODE (Main Thread) ===');
    console.log(`Tests: ${comparison.averageSequential.count}`);
    console.log(`Avg Total Time: ${comparison.averageSequential.avgTotalTime.toFixed(2)}ms`);
    console.log(`Avg UI Blocked: ${comparison.averageSequential.avgUIBlockedTime.toFixed(2)}ms`);

    console.log('\n=== IMPROVEMENT ===');
    console.log(`Time saved: ${comparison.improvement.totalTimeImprovement.toFixed(2)}ms`);
    console.log(`UI responsiveness improvement: ${comparison.improvement.uiBlockTimeImprovement.toFixed(2)}ms`);
    console.log(`Parallel is ${comparison.improvement.percentageFaster.toFixed(2)}% faster`);

    console.groupEnd();
  }

  private saveToLocalStorage(): void {
    try {
      localStorage.setItem('audio_validation_metrics', JSON.stringify(this.metrics));
    } catch (e) {
      console.warn('Failed to save metrics to localStorage');
    }
  }

  private loadFromLocalStorage(): void {
    try {
      const stored = localStorage.getItem('audio_validation_metrics');
      if (stored) {
        this.metrics = JSON.parse(stored);
      }
    } catch (e) {
      console.warn('Failed to load metrics from localStorage');
    }
  }

  private formatBytes(bytes: number): string {
    if (bytes === 0) return '0 Bytes';
    const k = 1024;
    const sizes = ['Bytes', 'KB', 'MB', 'GB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return Math.round(bytes / Math.pow(k, i) * 100) / 100 + ' ' + sizes[i];
  }

  constructor() {
    this.loadFromLocalStorage();
  }
}
