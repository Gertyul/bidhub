import { describe, expect, it } from 'vitest';
import { bidLimits, moveBid, parseDollars, quickAmount, resolveBid } from './bidDraft';

const limits = bidLimits(4_850_000, 6_000_000);

describe('parseDollars', () => {
  it.each([
    ['48750', 4_875_000],
    ['48,750', 4_875_000],
    ['$48,750', 4_875_000],
    [' 48 750 ', 4_875_000],
  ])('reads %s', (text, cents) => expect(parseDollars(text)).toBe(cents));

  it.each(['', '12.50', '1,23', '-5', '1e5', 'ten', '4,8750'])('rejects "%s"', (text) =>
    expect(parseDollars(text)).toBeUndefined(),
  );
});

describe('resolveBid', () => {
  it('follows the minimum when the price overtakes a chosen amount', () => {
    expect(resolveBid({ source: 'steps', cents: 4_000_000 }, limits)).toEqual({ cents: 4_875_000 });
  });

  it('keeps a typed amount and explains what is wrong', () => {
    expect(resolveBid({ source: 'typed', text: '48,000' }, limits)).toEqual({
      cents: 4_800_000,
      error: 'Minimum bid is $48,750',
    });
    expect(resolveBid({ source: 'typed', text: '61000' }, limits).error).toBe(
      'You have $60,000 free in your wallet',
    );
    expect(resolveBid({ source: 'typed', text: '1.5' }, limits).error).toBe(
      'Whole dollars only, for example 48,750',
    );
    expect(resolveBid({ source: 'typed', text: ' ' }, limits).error).toBe('Enter an amount in dollars');
  });

  it('offers one, two and five steps', () => {
    expect([1, 2, 5].map((multiplier) => quickAmount(multiplier as 1 | 2 | 5, limits))).toEqual([
      4_875_000, 4_900_000, 4_975_000,
    ]);
    expect(resolveBid({ source: 'quick', multiplier: 5 }, limits)).toEqual({ cents: 4_975_000 });
  });
});

describe('moveBid', () => {
  it('stays between the minimum and the wallet', () => {
    expect(moveBid({ source: 'steps', cents: 0 }, -1, limits)).toEqual({ source: 'steps', cents: 4_875_000 });
    expect(moveBid({ source: 'steps', cents: 6_000_000 }, 1, limits)).toEqual({
      source: 'steps',
      cents: 6_000_000,
    });
  });

  it('starts from the minimum when the typed text is not an amount', () => {
    expect(moveBid({ source: 'typed', text: 'abc' }, 1, limits)).toEqual({
      source: 'steps',
      cents: 4_900_000,
    });
  });
});
