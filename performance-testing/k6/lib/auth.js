import http from 'k6/http';
import { fail } from 'k6';
import { settings } from './config.js';

export function authenticate() {
  const { username, password, token } = settings.auth;
  if (token) {
    return token;
  }

  if (!username || !password) {
    fail('Set TEST_USERNAME and TEST_PASSWORD, or provide TEST_TOKEN.');
  }

  const response = http.post(
    `${settings.baseUrl}/identity/token/generate`,
    JSON.stringify({ Email: username, Password: password }),
    {
      headers: { 'Content-Type': 'application/json' },
      tags: { name: 'POST /identity/token/generate', test_phase: 'setup' },
    },
  );

  if (response.status !== 200) {
    fail(`Authentication failed with HTTP ${response.status}.`);
  }

  let payload;
  try {
    payload = response.json();
  } catch {
    fail('Authentication failed: the token endpoint returned invalid JSON.');
  }

  if (!payload || typeof payload.accessToken !== 'string' || !payload.accessToken) {
    fail('Authentication failed: the response does not contain a valid accessToken.');
  }

  return payload.accessToken;
}

export function bearerHeaders(accessToken) {
  if (!accessToken) {
    fail('Cannot create an Authorization header without an access token.');
  }

  return { Authorization: `Bearer ${accessToken}` };
}
