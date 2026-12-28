import { settings } from './lib/config.js';
import { readWorkOrders, setup as setupWorkOrders } from './lib/workorders.js';

export function setup() {
  return setupWorkOrders();
}

export const options = {
  tags: { test_environment: settings.environment },
  scenarios: {
    stress: {
      executor: 'ramping-vus',
      startVUs: 1,
      stages: [
        { duration: settings.stressStepDuration, target: Math.ceil(settings.stressMaxVus / 6) },
        { duration: settings.stressStepDuration, target: Math.ceil(settings.stressMaxVus / 3) },
        { duration: settings.stressStepDuration, target: Math.ceil(settings.stressMaxVus / 1.5) },
        { duration: settings.stressStepDuration, target: settings.stressMaxVus },
        { duration: '30s', target: 0 },
      ],
      gracefulRampDown: '30s',
    },
  },
  thresholds: settings.thresholds,
};

export default function (data) {
  readWorkOrders(data.accessToken);
}
