import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ValidationResult } from './audio-validation.service';

const VALIDATION_THRESHOLDS = {
  MIN_DURATION: 10,
  MAX_DURATION: 7200,
  MIN_SAMPLE_RATE: 22050,
  MIN_RMS: 0.01,
  MAX_RMS: 0.9,
  HUMAN_VOICE_MIN_FREQ: 85,
  HUMAN_VOICE_MAX_FREQ: 8000,
  MUSIC_DETECTION_THRESHOLD: 0.6,
  NOISE_THRESHOLD: 0.3,
  SILENCE_THRESHOLD: 0.02
};

@Injectable({
  providedIn: 'root'
})
export class SequentialAudioValidationService {

  validateAudio(file: File): Observable<any> {
    return new Observable(observer => {
      const startTime = performance.now();

      observer.next({
        type: 'VALIDATION_STARTED',
        fileName: file.name,
        fileSize: file.size
      });

      const reader = new FileReader();

      reader.onload = async (event) => {
        try {
          const arrayBuffer = event.target?.result as ArrayBuffer;
          const readTime = performance.now();

          observer.next({
            type: 'VALIDATION_PROGRESS',
            progress: 10,
            message: 'File read complete'
          });

          const audioContext = new OfflineAudioContext(1, 44100 * 600, 44100);
          const audioBuffer = await audioContext.decodeAudioData(arrayBuffer);
          const decodeTime = performance.now();

          observer.next({
            type: 'VALIDATION_PROGRESS',
            progress: 20,
            message: 'Extracting audio features...'
          });

          const channelData = audioBuffer.getChannelData(0);
          const sampleRate = audioBuffer.sampleRate;

          const features = this.extractAudioFeatures(channelData, sampleRate);
          const featuresTime = performance.now();

          observer.next({
            type: 'VALIDATION_PROGRESS',
            progress: 40,
            message: 'Analyzing voice characteristics...'
          });

          const voiceDetection = this.detectHumanVoice(features);
          const musicDetection = this.detectMusicPresence(features);
          const voiceTime = performance.now();

          observer.next({
            type: 'VALIDATION_PROGRESS',
            progress: 60,
            message: 'Detecting background noise...'
          });

          const noiseDetection = this.detectEnvironmentalNoise(features);
          const speakerDetection = this.detectMultipleSpeakers(features, channelData, sampleRate);
          const noiseTime = performance.now();

          observer.next({
            type: 'VALIDATION_PROGRESS',
            progress: 80,
            message: 'Validating audio quality...'
          });

          const qualityValidation = this.validateAudioQuality(features);
          const qualityTime = performance.now();

          const validationResult: ValidationResult = {
            isValid:
              voiceDetection.isHumanVoice &&
              !musicDetection.isMusic &&
              !noiseDetection.hasNoise &&
              !speakerDetection.hasMultipleSpeakers &&
              qualityValidation.isGoodQuality,
            features,
            detections: {
              voice: voiceDetection,
              music: musicDetection,
              noise: noiseDetection,
              multipleSpeakers: speakerDetection,
              quality: qualityValidation
            },
            reasons: []
          };

          if (!voiceDetection.isHumanVoice) {
            validationResult.reasons.push('No clear human voice detected for audiobook narration');
          }

          if (musicDetection.isMusic) {
            validationResult.reasons.push('Background music detected - audiobooks should contain only narration');
          }

          if (noiseDetection.hasNoise) {
            validationResult.reasons.push('Environmental noise detected - affects narration clarity');
          }

          if (speakerDetection.hasMultipleSpeakers) {
            validationResult.reasons.push('Multiple speakers or voices detected - audiobooks should have single narrator');
          }

          if (!qualityValidation.isGoodQuality) {
            validationResult.reasons.push(...qualityValidation.issues);
          }

          const endTime = performance.now();

          observer.next({
            type: 'VALIDATION_PROGRESS',
            progress: 100,
            message: 'Validation complete'
          });

          observer.next({
            type: 'VALIDATION_COMPLETE',
            result: validationResult,
            fileInfo: {
              name: file.name,
              size: file.size,
              type: file.type
            },
            metrics: {
              totalTime: endTime - startTime,
              readTime: readTime - startTime,
              decodeTime: decodeTime - readTime,
              featuresTime: featuresTime - decodeTime,
              voiceAnalysisTime: voiceTime - featuresTime,
              noiseAnalysisTime: noiseTime - voiceTime,
              qualityCheckTime: qualityTime - noiseTime,
              mode: 'sequential'
            }
          });

          observer.complete();
        } catch (error: any) {
          observer.next({
            type: 'VALIDATION_ERROR',
            error: error.message,
            fileInfo: {
              name: file.name,
              size: file.size,
              type: file.type
            }
          });
          observer.complete();
        }
      };

      reader.onerror = () => {
        observer.error(new Error('Failed to read audio file'));
      };

      reader.readAsArrayBuffer(file);
    });
  }

  private extractAudioFeatures(channelData: Float32Array, sampleRate: number) {
    const features = {
      duration: channelData.length / sampleRate,
      sampleRate: sampleRate,
      rms: this.calculateRMS(channelData),
      zeroCrossingRate: this.calculateZeroCrossingRate(channelData),
      spectralCentroid: this.calculateSpectralCentroid(channelData, sampleRate),
      energy: this.calculateEnergy(channelData),
      silenceRatio: this.calculateSilenceRatio(channelData),
      dynamicRange: this.calculateDynamicRange(channelData),
      fundamentalFrequency: this.estimateFundamentalFrequency(channelData, sampleRate)
    };

    return features;
  }

  private calculateRMS(data: Float32Array): number {
    let sum = 0;
    for (let i = 0; i < data.length; i++) {
      sum += data[i] * data[i];
    }
    return Math.sqrt(sum / data.length);
  }

  private calculateZeroCrossingRate(data: Float32Array): number {
    let crossings = 0;
    for (let i = 1; i < data.length; i++) {
      if ((data[i] >= 0 && data[i - 1] < 0) || (data[i] < 0 && data[i - 1] >= 0)) {
        crossings++;
      }
    }
    return crossings / data.length;
  }

  private calculateEnergy(data: Float32Array): number {
    let energy = 0;
    for (let i = 0; i < data.length; i++) {
      energy += data[i] * data[i];
    }
    return energy / data.length;
  }

  private calculateSpectralCentroid(data: Float32Array, sampleRate: number): number {
    const fftSize = Math.min(2048, data.length);
    const halfSize = fftSize / 2;

    let numerator = 0;
    let denominator = 0;

    for (let i = 0; i < halfSize; i++) {
      const frequency = (i * sampleRate) / fftSize;
      const magnitude = i < data.length ? Math.abs(data[i]) : 0;

      numerator += frequency * magnitude;
      denominator += magnitude;
    }

    return denominator > 0 ? numerator / denominator : 0;
  }

  private calculateSilenceRatio(data: Float32Array): number {
    let silentSamples = 0;
    const threshold = VALIDATION_THRESHOLDS.SILENCE_THRESHOLD;

    for (let i = 0; i < data.length; i++) {
      if (Math.abs(data[i]) < threshold) {
        silentSamples++;
      }
    }

    return silentSamples / data.length;
  }

  private calculateDynamicRange(data: Float32Array): number {
    let min = Infinity;
    let max = -Infinity;

    for (let i = 0; i < data.length; i++) {
      if (data[i] < min) min = data[i];
      if (data[i] > max) max = data[i];
    }

    return max - min;
  }

  private estimateFundamentalFrequency(data: Float32Array, sampleRate: number): number {
    const minLag = Math.floor(sampleRate / 500);
    const maxLag = Math.floor(sampleRate / 50);
    const correlations = [];

    for (let lag = minLag; lag < maxLag && lag < data.length / 2; lag++) {
      let correlation = 0;
      for (let i = 0; i < data.length - lag; i++) {
        correlation += data[i] * data[i + lag];
      }
      correlations.push({ lag, correlation });
    }

    let maxCorrelation = -Infinity;
    let bestLag = 0;

    for (const { lag, correlation } of correlations) {
      if (correlation > maxCorrelation) {
        maxCorrelation = correlation;
        bestLag = lag;
      }
    }

    return bestLag > 0 ? sampleRate / bestLag : 0;
  }

  private detectMusicPresence(features: any) {
    const musicIndicators = {
      hasRhythmicPattern: features.zeroCrossingRate > 0.15 && features.zeroCrossingRate < 0.25,
      hasWideFrequencyRange: features.spectralCentroid > 3000,
      hasSteadyEnergy: features.dynamicRange < 0.3,
      hasHighSilenceRatio: features.silenceRatio > 0.4
    };

    const indicatorCount = Object.values(musicIndicators).filter(Boolean).length;
    const musicProbability = indicatorCount / Object.keys(musicIndicators).length;

    return {
      isMusic: musicProbability > VALIDATION_THRESHOLDS.MUSIC_DETECTION_THRESHOLD,
      probability: musicProbability,
      indicators: musicIndicators
    };
  }

  private detectHumanVoice(features: any) {
    const isInVoiceFrequencyRange =
      features.fundamentalFrequency >= VALIDATION_THRESHOLDS.HUMAN_VOICE_MIN_FREQ &&
      features.fundamentalFrequency <= VALIDATION_THRESHOLDS.HUMAN_VOICE_MAX_FREQ;

    const hasVoiceCharacteristics =
      features.spectralCentroid > 1000 &&
      features.spectralCentroid < 4000 &&
      features.zeroCrossingRate > 0.05 &&
      features.zeroCrossingRate < 0.3;

    const hasGoodDynamicRange =
      features.dynamicRange > 0.1 &&
      features.dynamicRange < 1.5;

    const hasModerateSilence =
      features.silenceRatio > 0.1 &&
      features.silenceRatio < 0.5;

    const voiceIndicators = {
      isInVoiceFrequencyRange,
      hasVoiceCharacteristics,
      hasGoodDynamicRange,
      hasModerateSilence
    };

    const indicatorCount = Object.values(voiceIndicators).filter(Boolean).length;
    const voiceProbability = indicatorCount / Object.keys(voiceIndicators).length;

    return {
      isHumanVoice: voiceProbability >= 0.75,
      probability: voiceProbability,
      indicators: voiceIndicators
    };
  }

  private detectEnvironmentalNoise(features: any) {
    const hasHighZCR = features.zeroCrossingRate > VALIDATION_THRESHOLDS.NOISE_THRESHOLD;
    const hasIrregularEnergy = features.energy < 0.005 || features.energy > 0.8;
    const hasHighSilence = features.silenceRatio > 0.6;

    return {
      hasNoise: hasHighZCR || hasIrregularEnergy || hasHighSilence,
      indicators: {
        hasHighZCR,
        hasIrregularEnergy,
        hasHighSilence
      }
    };
  }

  private detectMultipleSpeakers(features: any, channelData: Float32Array, sampleRate: number) {
    const chunkSize = Math.floor(sampleRate * 2);
    const chunks = [];

    for (let i = 0; i < channelData.length; i += chunkSize) {
      const chunk = channelData.slice(i, i + chunkSize);
      if (chunk.length > 0) {
        chunks.push(this.estimateFundamentalFrequency(chunk, sampleRate));
      }
    }

    if (chunks.length < 2) {
      return { hasMultipleSpeakers: false, variation: 0 };
    }

    const mean = chunks.reduce((sum, val) => sum + val, 0) / chunks.length;
    const variance = chunks.reduce((sum, val) => sum + Math.pow(val - mean, 2), 0) / chunks.length;
    const stdDev = Math.sqrt(variance);
    const coefficientOfVariation = mean > 0 ? stdDev / mean : 0;

    return {
      hasMultipleSpeakers: coefficientOfVariation > 0.3,
      variation: coefficientOfVariation
    };
  }

  private validateAudioQuality(features: any) {
    const issues = [];

    if (features.duration < VALIDATION_THRESHOLDS.MIN_DURATION) {
      issues.push(`Duration too short: ${features.duration.toFixed(2)}s (minimum ${VALIDATION_THRESHOLDS.MIN_DURATION}s)`);
    }

    if (features.duration > VALIDATION_THRESHOLDS.MAX_DURATION) {
      issues.push(`Duration too long: ${features.duration.toFixed(2)}s (maximum ${VALIDATION_THRESHOLDS.MAX_DURATION}s)`);
    }

    if (features.sampleRate < VALIDATION_THRESHOLDS.MIN_SAMPLE_RATE) {
      issues.push(`Sample rate too low: ${features.sampleRate}Hz (minimum ${VALIDATION_THRESHOLDS.MIN_SAMPLE_RATE}Hz)`);
    }

    if (features.rms < VALIDATION_THRESHOLDS.MIN_RMS) {
      issues.push(`Audio level too low: RMS ${features.rms.toFixed(4)}`);
    }

    if (features.rms > VALIDATION_THRESHOLDS.MAX_RMS) {
      issues.push(`Audio level too high: RMS ${features.rms.toFixed(4)} (possible clipping)`);
    }

    if (features.silenceRatio > 0.5) {
      issues.push(`Too much silence: ${(features.silenceRatio * 100).toFixed(1)}%`);
    }

    return {
      isGoodQuality: issues.length === 0,
      issues
    };
  }
}
