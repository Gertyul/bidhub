type LotImageBase = { src: string; smallSrc: string; alt: string; ratio?: number };

export type LotImage =
  (LotImageBase & { kind: 'cutout'; normalSrc: string | null }) | (LotImageBase & { kind: 'photo' });

export type LotStatus =
  | { phase: 'live'; standing: 'watching' | 'leading' | 'outbid'; endsAt: number; paddle?: number }
  | { phase: 'upcoming'; startsLabel: string }
  | { phase: 'sold'; soldLabel: string; toYou?: boolean };

export type LotSummary = {
  id?: string;
  number: number;
  title: string;
  description: string;
  image: LotImage | null;
  hue: string;
  priceCents: number;
  bidCount?: number;
  estimateCents?: { low: number; high: number };
  status: LotStatus;
};
