import { settings } from './lib/config.js';
import { readWorkOrders, setup as setupWorkOrders } from './lib/workorders.js';

export function setup() {
  return setupWorkOrders();
}

export const options = {
  tags: { test_environment: settings.environment },
  scenarios: {
    baseline: {
      executor: 'shared-iterations',
      vus: 1,
      iterations: settings.baselineIterations,
      maxDuration: settings.baselineMaxDuration,
    },
  },
  thresholds: settings.thresholds,
};

export default function (data) {
  readWorkOrders(data.accessToken);
}
