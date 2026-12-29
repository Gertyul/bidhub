import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { categories } from './categories';
import { toLotImage, toUpcomingLot } from './upcoming';

const photo: components['schemas']['PhotoResponse'] = {
  id: 'photo',
  kind: 'Cutout',
  sources: [
    { url: '/320', width: 122, height: 320 },
    { url: '/640', width: 244, height: 640 },
    { url: '/900', width: 343, height: 900 },
  ],
  normalMapUrl: '/normal',
};

const lot: components['schemas']['PublicLotSummary'] = {
  id: 'lot',
  number: 7,
  title: 'Inlaid brass ewer',
  category: 'jewels-and-objects',
  attributes: { metal: 'None', maker: 'Ahmad', year: 1223, working: false },
  photo,
  startPriceCents: 1_100_000,
  startsAt: '2027-01-04T12:00:00Z',
  endsAt: '2027-01-06T12:00:00Z',
};

describe('toLotImage', () => {
  it('takes the smallest source that is large enough, or the largest there is', () => {
    expect(toLotImage(photo, 'Ewer')).toEqual({
      kind: 'cutout',
      src: '/900',
      smallSrc: '/640',
      normalSrc: '/normal',
      alt: 'Ewer',
      ratio: 122 / 320,
    });
  });

  it('keeps a photo with its background a photo', () => {
    expect(toLotImage({ ...photo, kind: 'Photo', normalMapUrl: null }, 'Ewer')).toMatchObject({
      kind: 'photo',
    });
  });
});

describe('toUpcomingLot', () => {
  const now = Date.parse('2026-12-29T12:00:00Z');

  it('describes the lot by its known attributes', () => {
    expect(toUpcomingLot(lot, now)).toMatchObject({
      number: 7,
      description: 'Ahmad · 1223',
      priceCents: 1_100_000,
      startsAt: Date.parse(lot.startsAt),
      thumbnailSrc: '/320',
      hue: categories['jewels-and-objects'].hue,
    });
  });

  it('survives a missing photo and an unknown category', () => {
    expect(toUpcomingLot({ ...lot, photo: null, category: 'constructor' }, now)).toMatchObject({
      image: null,
      thumbnailSrc: null,
      hue: '#14191a',
    });
  });
});
