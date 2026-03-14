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

const extractAudioFeatures = (channelData, sampleRate) => {
  const features = {
    duration: channelData.length / sampleRate,
    sampleRate: sampleRate,
    rms: calculateRMS(channelData),
    zeroCrossingRate: calculateZeroCrossingRate(channelData),
    spectralCentroid: calculateSpectralCentroid(channelData, sampleRate),
    energy: calculateEnergy(channelData),
    silenceRatio: calculateSilenceRatio(channelData),
    dynamicRange: calculateDynamicRange(channelData),
    fundamentalFrequency: estimateFundamentalFrequency(channelData, sampleRate)
  };

  return features;
};

const calculateRMS = (data) => {
  let sum = 0;
  for (let i = 0; i < data.length; i++) {
    sum += data[i] * data[i];
  }
  return Math.sqrt(sum / data.length);
};

const calculateZeroCrossingRate = (data) => {
  let crossings = 0;
  for (let i = 1; i < data.length; i++) {
    if ((data[i] >= 0 && data[i - 1] < 0) || (data[i] < 0 && data[i - 1] >= 0)) {
      crossings++;
    }
  }
  return crossings / data.length;
};

const calculateEnergy = (data) => {
  let energy = 0;
  for (let i = 0; i < data.length; i++) {
    energy += data[i] * data[i];
  }
  return energy / data.length;
};

const calculateSpectralCentroid = (data, sampleRate) => {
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
};

const calculateSilenceRatio = (data) => {
  let silentSamples = 0;
  const threshold = VALIDATION_THRESHOLDS.SILENCE_THRESHOLD;

  for (let i = 0; i < data.length; i++) {
    if (Math.abs(data[i]) < threshold) {
      silentSamples++;
    }
  }

  return silentSamples / data.length;
};

const calculateDynamicRange = (data) => {
  let min = Infinity;
  let max = -Infinity;

  for (let i = 0; i < data.length; i++) {
    if (data[i] < min) min = data[i];
    if (data[i] > max) max = data[i];
  }

  return max - min;
};

const estimateFundamentalFrequency = (data, sampleRate) => {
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
};

const detectMusicPresence = (features) => {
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
};

const detectHumanVoice = (features) => {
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
};

const detectEnvironmentalNoise = (features) => {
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
};

const detectMultipleSpeakers = (features, channelData, sampleRate) => {
  const chunkSize = Math.floor(sampleRate * 2);
  const chunks = [];

  for (let i = 0; i < channelData.length; i += chunkSize) {
    const chunk = channelData.slice(i, i + chunkSize);
    if (chunk.length > 0) {
      chunks.push(estimateFundamentalFrequency(chunk, sampleRate));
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
};

const validateAudioQuality = (features) => {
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
};

const validateAudiobook = async (audioBuffer) => {
  try {
    const channelData = audioBuffer.getChannelData(0);
    const sampleRate = audioBuffer.sampleRate;

    self.postMessage({
      type: 'VALIDATION_PROGRESS',
      progress: 20,
      message: 'Extracting audio features...'
    });

    const features = extractAudioFeatures(channelData, sampleRate);

    self.postMessage({
      type: 'VALIDATION_PROGRESS',
      progress: 40,
      message: 'Analyzing voice characteristics...'
    });

    const voiceDetection = detectHumanVoice(features);
    const musicDetection = detectMusicPresence(features);

    self.postMessage({
      type: 'VALIDATION_PROGRESS',
      progress: 60,
      message: 'Detecting background noise...'
    });

    const noiseDetection = detectEnvironmentalNoise(features);
    const speakerDetection = detectMultipleSpeakers(features, channelData, sampleRate);

    self.postMessage({
      type: 'VALIDATION_PROGRESS',
      progress: 80,
      message: 'Validating audio quality...'
    });

    const qualityValidation = validateAudioQuality(features);

    const validationResult = {
      isValid:
        //voiceDetection.isHumanVoice &&
        !musicDetection.isMusic &&
        !noiseDetection.hasNoise &&
        //!speakerDetection.hasMultipleSpeakers &&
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

   // if (!voiceDetection.isHumanVoice) {
     // validationResult.reasons.push('No clear human voice detected for audiobook narration');
    //}

    if (musicDetection.isMusic) {
      validationResult.reasons.push('Background music detected - audiobooks should contain only narration');
    }

    if (noiseDetection.hasNoise) {
      validationResult.reasons.push('Environmental noise detected - affects narration clarity');
    }

   // if (speakerDetection.hasMultipleSpeakers) {
     // validationResult.reasons.push('Multiple speakers or voices detected - audiobooks should have single narrator');
    //}

    if (!qualityValidation.isGoodQuality) {
      validationResult.reasons.push(...qualityValidation.issues);
    }

    self.postMessage({
      type: 'VALIDATION_PROGRESS',
      progress: 100,
      message: 'Validation complete'
    });

    return validationResult;
  } catch (error) {
    throw new Error(`Validation error: ${error.message}`);
  }
};

const decodeAudioData = async (arrayBuffer) => {
  const audioContext = new OfflineAudioContext(1, arrayBuffer.byteLength, 44100);

  try {
    const audioBuffer = await audioContext.decodeAudioData(arrayBuffer.slice(0));
    return audioBuffer;
  } catch (error) {
    throw new Error(`Failed to decode audio: ${error.message}`);
  }
};

self.onmessage = async (event) => {
  const { type, channelData, sampleRate, fileInfo, startTime, readTime, decodeTime } = event.data;

  try {
    switch (type) {
      case 'VALIDATE_AUDIO':
        const workerStartTime = performance.now();

        self.postMessage({
          type: 'VALIDATION_STARTED',
          fileName: fileInfo.name,
          fileSize: fileInfo.size
        });

        const audioBuffer = {
          getChannelData: () => channelData,
          sampleRate: sampleRate,
          length: channelData.length,
          duration: channelData.length / sampleRate
        };

        const featuresStart = performance.now();
        const result = await validateAudiobook(audioBuffer);
        const featuresEnd = performance.now();

        const totalTime = performance.now() - startTime;

        self.postMessage({
          type: 'VALIDATION_COMPLETE',
          result,
          fileInfo,
          metrics: {
            totalTime,
            readTime,
            decodeTime,
            featuresTime: featuresEnd - featuresStart,
            voiceAnalysisTime: 0,
            noiseAnalysisTime: 0,
            qualityCheckTime: 0,
            mode: 'parallel'
          }
        });
        break;

      case 'TERMINATE':
        self.close();
        break;

      default:
        throw new Error(`Unknown message type: ${type}`);
    }
  } catch (error) {
    self.postMessage({
      type: 'VALIDATION_ERROR',
      error: error.message,
      fileInfo
    });
  }
};
