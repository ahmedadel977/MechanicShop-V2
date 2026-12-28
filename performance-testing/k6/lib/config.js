const env = (name, fallback = '') => __ENV[name] || fallback;
const positiveNumber = (name, fallback) => {
  const value = Number(env(name, String(fallback)));
  if (!Number.isFinite(value) || value <= 0) {
    throw new Error(`${name} must be a positive number.`);
  }
  return value;
};

const p95Ms = positiveNumber('THRESHOLD_P95_MS', 1000);
const p99Ms = positiveNumber('THRESHOLD_P99_MS', 2000);
const maxFailureRate = positiveNumber('THRESHOLD_ERROR_RATE', 0.01);

export const settings = {
  baseUrl: env('BASE_URL', 'https://localhost:7169').replace(/\/$/, ''),
  environment: env('TEST_ENVIRONMENT', 'local'),
  thinkTimeSeconds: Number(env('THINK_TIME_SECONDS', '1')),
  baselineIterations: positiveNumber('BASELINE_ITERATIONS', 10),
  baselineMaxDuration: env('BASELINE_MAX_DURATION', '2m'),
  loadMaxVus: positiveNumber('LOAD_MAX_VUS', 10),
  loadRampUp: env('LOAD_RAMP_UP', '2m'),
  loadHold: env('LOAD_HOLD', '2m'),
  loadRampDown: env('LOAD_RAMP_DOWN', '1m'),
  stressMaxVus: positiveNumber('STRESS_MAX_VUS', 30),
  stressStepDuration: env('STRESS_STEP_DURATION', '1m'),
  spikeBaseVus: positiveNumber('SPIKE_BASE_VUS', 1),
  spikeMaxVus: positiveNumber('SPIKE_MAX_VUS', 20),
  spikeRampDuration: env('SPIKE_RAMP_DURATION', '10s'),
  spikeDuration: env('SPIKE_DURATION', '10s'),
  spikeHoldDuration: env('SPIKE_HOLD_DURATION', '1m'),
  spikeRecoveryDuration: env('SPIKE_RECOVERY_DURATION', '10s'),
  spikeSettleDuration: env('SPIKE_SETTLE_DURATION', '30s'),
  soakVus: positiveNumber('SOAK_VUS', 5),
  soakDuration: env('SOAK_DURATION', '15m'),
  auth: {
    username: env('TEST_USERNAME'),
    password: env('TEST_PASSWORD'),
    token: env('TEST_TOKEN'),
  },
  thresholds: {
    'http_req_duration{endpoint:workorders}': [
      `p(95)<${p95Ms}`,
      `p(99)<${p99Ms}`,
    ],
    'http_req_failed{endpoint:workorders}': [`rate<${maxFailureRate}`],
    checks: ['rate>0.99'],
  },
};
