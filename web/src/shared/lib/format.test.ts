import { describe, expect, it } from 'vitest';
import { formatDollarAmount, formatMoney } from './money';
import { describeDuration, formatClock, secondsLeft } from './time';

describe('money', () => {
  it('shows cents only when there are any', () => {
    expect(formatMoney(4_850_000)).toBe('$48,500');
    expect(formatMoney(12_345)).toBe('$123.45');
    expect(formatDollarAmount(4_850_000)).toBe('48,500');
  });
});

describe('time', () => {
  it('rounds the remaining time up and never goes below zero', () => {
    expect(secondsLeft(10_001, 0)).toBe(11);
    expect(secondsLeft(0, 5_000)).toBe(0);
  });

  it.each([
    [0, '00:00'],
    [59, '00:59'],
    [312, '05:12'],
    [3_734, '1:02:14'],
  ])('formats %i seconds as a clock', (seconds, clock) => expect(formatClock(seconds)).toBe(clock));

  it.each([
    [0, '0 seconds'],
    [1, '1 second'],
    [60, '1 minute'],
    [312, '5 minutes 12 seconds'],
    [3_661, '1 hour 1 minute 1 second'],
  ])('describes %i seconds in words', (seconds, text) => expect(describeDuration(seconds)).toBe(text));
});
