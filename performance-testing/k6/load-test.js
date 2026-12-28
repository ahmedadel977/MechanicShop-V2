import { settings } from './lib/config.js';
import { readWorkOrders, setup as setupWorkOrders } from './lib/workorders.js';

export function setup() {
  return setupWorkOrders();
}

export const options = {
  tags: { test_environment: settings.environment },
  scenarios: {
    load: {
      executor: 'ramping-vus',
      startVUs: 1,
      stages: [
        { duration: settings.loadRampUp, target: Math.ceil(settings.loadMaxVus / 5) },
        { duration: settings.loadHold, target: Math.ceil(settings.loadMaxVus / 2) },
        { duration: settings.loadHold, target: settings.loadMaxVus },
        { duration: settings.loadRampDown, target: 0 },
      ],
      gracefulRampDown: '30s',
    },
  },
  thresholds: settings.thresholds,
};

export default function (data) {
  readWorkOrders(data.accessToken);
}
