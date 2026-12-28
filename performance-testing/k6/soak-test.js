import { settings } from './lib/config.js';
import { readWorkOrders, setup as setupWorkOrders } from './lib/workorders.js';

export function setup() {
  return setupWorkOrders();
}

export const options = {
  tags: { test_environment: settings.environment },
  scenarios: {
    soak: {
      executor: 'constant-vus',
      vus: settings.soakVus,
      duration: settings.soakDuration,
      gracefulStop: '30s',
    },
  },
  thresholds: settings.thresholds,
};

export default function (data) {
  readWorkOrders(data.accessToken);
}
