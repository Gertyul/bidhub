import { formatDollarAmount, formatMoney } from '@/shared/lib/money';
import { bidStep, lowerByStep, raiseByStep } from './bidStep';

export type BidLimits = {
  minimumCents: number;
  availableCents: number;
  stepCents: number;
};

export const quickMultipliers = [1, 2, 5] as const;
export type QuickMultiplier = (typeof quickMultipliers)[number];

export type BidDraft =
  | { source: 'steps'; cents: number }
  | { source: 'quick'; multiplier: QuickMultiplier }
  | { source: 'typed'; text: string };

export type BidAmount = { cents: number; error?: undefined } | { cents?: number; error: string };

const wholeDollars = /^\$?\s*(\d+|\d{1,3}([,\s]\d{3})+)$/;

export const parseDollars = (text: string) => {
  const trimmed = text.trim();
  return wholeDollars.test(trimmed) ? Number(trimmed.replace(/\D/g, '')) * 100 : undefined;
};

export const bidLimits = (priceCents: number, availableCents: number): BidLimits => {
  const stepCents = bidStep(priceCents);
  return { minimumCents: priceCents + stepCents, availableCents, stepCents };
};

const checkLimits = (cents: number, limits: BidLimits): BidAmount => {
  if (cents < limits.minimumCents) {
    return { cents, error: `Minimum bid is ${formatMoney(limits.minimumCents)}` };
  }
  if (cents > limits.availableCents) {
    return { cents, error: `You have ${formatMoney(limits.availableCents)} free in your wallet` };
  }
  return { cents };
};

export const quickAmount = (multiplier: QuickMultiplier, limits: BidLimits) =>
  limits.minimumCents + (multiplier - 1) * limits.stepCents;

export const resolveBid = (draft: BidDraft, limits: BidLimits): BidAmount => {
  if (draft.source === 'steps') {
    return checkLimits(Math.max(draft.cents, limits.minimumCents), limits);
  }
  if (draft.source === 'quick') {
    return checkLimits(quickAmount(draft.multiplier, limits), limits);
  }
  if (draft.text.trim() === '') {
    return { error: 'Enter an amount in dollars' };
  }
  const cents = parseDollars(draft.text);
  return cents === undefined
    ? { error: `Whole dollars only, for example ${formatDollarAmount(limits.minimumCents)}` }
    : checkLimits(cents, limits);
};

export const moveBid = (draft: BidDraft, direction: 1 | -1, limits: BidLimits): BidDraft => {
  const from = resolveBid(draft, limits).cents ?? limits.minimumCents;
  const moved = direction === 1 ? raiseByStep(from) : lowerByStep(from);
  const highest = Math.max(limits.minimumCents, limits.availableCents);
  return { source: 'steps', cents: Math.min(highest, Math.max(limits.minimumCents, moved)) };
};
