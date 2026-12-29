import { describe, expect, it } from 'vitest';
import { ApiError, readServerOffset, shouldRetry } from './client';

const now = Date.parse('2026-12-29T12:00:00Z');
const answerAt = (date?: string) => new Response(null, date ? { headers: { Date: date } } : {});

describe('readServerOffset', () => {
  it('measures how far the server clock is ahead', () => {
    expect(readServerOffset(answerAt('Tue, 29 Dec 2026 12:05:00 GMT'), now)).toBe(300_000);
  });

  it('ignores the delay of an ordinary answer', () => {
    expect(readServerOffset(answerAt('Tue, 29 Dec 2026 11:59:59 GMT'), now)).toBe(0);
  });

  it('trusts the local clock when the server does not send the time', () => {
    expect(readServerOffset(answerAt(), now)).toBe(0);
  });
});

describe('shouldRetry', () => {
  it('repeats network and server errors three times', () => {
    expect(shouldRetry(2, new TypeError('Failed to fetch'))).toBe(true);
    expect(shouldRetry(2, new ApiError(503))).toBe(true);
    expect(shouldRetry(3, new ApiError(503))).toBe(false);
  });

  it('does not repeat a request that the server refused', () => {
    expect(shouldRetry(0, new ApiError(429))).toBe(false);
  });
});
