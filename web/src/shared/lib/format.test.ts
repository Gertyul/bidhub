import { describe, expect, it } from 'vitest';
import { formatDollarAmount, formatMoney } from './money';
import { describeDuration, describeWait, formatClock, formatStart, splitWait, secondsLeft } from './time';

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

describe('waiting for a start', () => {
  it.each([
    [0, '00m 00s', '0 seconds'],
    [540, '09m 00s', '9 minutes'],
    [18_637, '5h 10m 37s', '5 hours 10 minutes 37 seconds'],
    [86_399, '23h 59m 59s', '23 hours 59 minutes 59 seconds'],
    [86_400, '1d 0h 00m', '1 day'],
    [97_500, '1d 3h 05m', '1 day 3 hours 5 minutes'],
    [7_779_600, '90d 1h 00m', '90 days 1 hour'],
  ])('shows %i seconds as a wait', (seconds, shown, spoken) => {
    expect(
      splitWait(seconds)
        .map(({ value, unit }) => value + unit)
        .join(' '),
    ).toBe(shown);
    expect(describeWait(seconds)).toBe(spoken);
  });

  it('names the day of the start by the calendar, not by hours', () => {
    const now = new Date(2026, 11, 30, 23, 50).getTime();
    const at = (day: number, hour: number) => new Date(2026, 11, day, hour, 5).getTime();
    expect(formatStart(at(30, 23), now)).toBe('Today, 11:05\u00a0PM');
    expect(formatStart(at(31, 0), now)).toBe('Tomorrow, 12:05\u00a0AM');
    expect(formatStart(at(32, 9), now)).toBe('Jan 1, 9:05\u00a0AM');
  });
});
