import http from 'k6/http';
import { check, sleep } from 'k6';
import { settings } from './config.js';
import { authenticate, bearerHeaders } from './auth.js';

export function setup() {
  return { accessToken: authenticate() };
}

export function readWorkOrders(accessToken) {
  const response = http.get(
    `${settings.baseUrl}/api/v1/workorders?page=1&pageSize=20`,
    {
      headers: bearerHeaders(accessToken),
      tags: { name: 'GET /api/v1/workorders', endpoint: 'workorders' },
    },
  );

  check(response, {
    'GET workorders returns HTTP 200': (result) => result.status === 200,
  });

  if (settings.thinkTimeSeconds > 0) {
    sleep(settings.thinkTimeSeconds);
  }

  return response;
}
