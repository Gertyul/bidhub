import { describe, expect, it } from 'vitest';
import { arrangeLots } from './gridRhythm';
import type { LotCardSize } from './LotCard';

const cells: Record<LotCardSize, number> = { standard: 1, tall: 2, wide: 2, xl: 4 };

const lot = (ratio: number, kind: 'photo' | 'cutout' = 'cutout') => ({
  image: { kind, ratio, src: '', smallSrc: '', normalSrc: null, alt: '' },
});

describe('arrangeLots', () => {
  it.each(Array.from({ length: 48 }, (_, index) => index + 1))('gives a size to each of %i lots', (count) => {
    const sizes = arrangeLots(Array.from({ length: count }, (_, index) => lot(0.4 + (index % 7) * 0.2)));
    expect(sizes).toHaveLength(count);
    if (count > 1) expect(sizes.reduce((sum, size) => sum + cells[size], 0) % 4).toBe(0);
  });

  it.each(Array.from({ length: 47 }, (_, index) => index + 2))(
    'fits a photo at any of %i places',
    (count) => {
      for (let place = 0; place < count; place += 1) {
        const withPhoto = (photo: number, others: number) =>
          arrangeLots(
            Array.from({ length: count }, (_, index) =>
              index === place ? lot(photo, 'photo') : lot(others),
            ),
          )[place];
        expect(['tall', 'xl'], `portrait at ${place}`).toContain(withPhoto(0.7, 1));
        expect(['wide', 'xl'], `landscape at ${place}`).toContain(withPhoto(1.5, 0.6));
      }
    },
  );

  it('keeps lots without a photo in the basic pattern', () => {
    expect(arrangeLots([{ image: null }, { image: null }, { image: null }, { image: null }])).toEqual([
      'xl',
      'tall',
      'standard',
      'standard',
    ]);
  });
});
