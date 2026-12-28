import { settings } from './lib/config.js';
import { readWorkOrders, setup as setupWorkOrders } from './lib/workorders.js';

export function setup() {
  return setupWorkOrders();
}

export const options = {
  tags: { test_environment: settings.environment },
  scenarios: {
    spike: {
      executor: 'ramping-vus',
      startVUs: settings.spikeBaseVus,
      stages: [
        { duration: settings.spikeRampDuration, target: settings.spikeBaseVus },
        { duration: settings.spikeDuration, target: settings.spikeMaxVus },
        { duration: settings.spikeHoldDuration, target: settings.spikeMaxVus },
        { duration: settings.spikeRecoveryDuration, target: settings.spikeBaseVus },
        { duration: settings.spikeSettleDuration, target: settings.spikeBaseVus },
      ],
      gracefulRampDown: '30s',
    },
  },
  thresholds: settings.thresholds,
};

export default function (data) {
  readWorkOrders(data.accessToken);
}
