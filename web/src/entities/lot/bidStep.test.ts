import { describe, expect, it } from 'vitest';
import { bidStep, lowerByStep, raiseByStep } from './bidStep';

describe('bidStep', () => {
  it.each([
    [0, 1],
    [49, 1],
    [50, 5],
    [199, 5],
    [200, 10],
    [999, 10],
    [1_000, 50],
    [4_999, 50],
    [5_000, 100],
    [19_999, 100],
    [20_000, 250],
    [49_999, 250],
    [50_000, 500],
    [99_999, 500],
    [100_000, 1_000],
    [2_000_000, 1_000],
  ])('is right for a price of $%i', (price, step) => {
    expect(bidStep(price * 100)).toBe(step * 100);
  });

  it('goes back the way it came across a boundary', () => {
    expect(raiseByStep(4_900)).toBe(5_000);
    expect(lowerByStep(5_000)).toBe(4_900);
  });
});
