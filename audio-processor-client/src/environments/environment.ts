export const environment = {
  production: false,
  apiUrl: 'http://localhost:5001/api/v1',

  features: {
    useWebWorkers: true,
    useAsyncValidation: true,
    enablePerformanceMetrics: true,
    logDetailedMetrics: true
  },

  mode: 'parallel' as 'parallel' | 'sequential'
};
