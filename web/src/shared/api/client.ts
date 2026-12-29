import createClient from 'openapi-fetch';
import { arrivedAt, fetchOnce } from './firstRequest';
import type { paths } from './schema';

export class ApiError extends Error {
  readonly status: number;

  constructor(status: number) {
    super(`The server answered ${status}.`);
    this.status = status;
  }
}

export const api = createClient<paths>({ fetch: fetchOnce });

const attempts = 3;

export const shouldRetry = (failures: number, error: Error) =>
  failures < attempts && !(error instanceof ApiError && error.status < 500);

const clockToleranceMs = 2000;

export const readServerOffset = (response: Response, now = arrivedAt(response)) => {
  const serverTime = Date.parse(response.headers.get('Date') ?? '');
  const offset = serverTime - now;
  return Number.isNaN(offset) || Math.abs(offset) < clockToleranceMs ? 0 : offset;
};
