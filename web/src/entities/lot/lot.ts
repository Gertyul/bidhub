export type LotImage =
  | { kind: 'cutout'; src: string; smallSrc: string; normalSrc: string; alt: string }
  | { kind: 'photo'; src: string; smallSrc: string; alt: string };

export type LotStatus =
  | { phase: 'live'; standing: 'watching' | 'leading' | 'outbid'; endsAt: number; paddle?: number }
  | { phase: 'upcoming'; startsLabel: string }
  | { phase: 'sold'; soldLabel: string; toYou?: boolean };

export type LotSummary = {
  number: number;
  title: string;
  description: string;
  image: LotImage | null;
  hue: string;
  priceCents: number;
  bidCount: number;
  estimateCents: { low: number; high: number };
  status: LotStatus;
};
