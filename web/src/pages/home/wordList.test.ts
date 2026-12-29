import { describe, expect, it } from 'vitest';
import { listBrowseWords } from './wordList';

const counts = [
  { key: 'glass', count: 2 },
  { key: 'furniture', count: 1 },
  { key: 'ceramics', count: 0 },
];

const read = (materials: string[][]) =>
  listBrowseWords(
    counts,
    materials.map((names) => ({ materials: names })),
  );

describe('listBrowseWords', () => {
  it('links categories that have lots and materials that lots are made of', () => {
    expect(read([['Gilt bronze'], []])).toEqual([
      { text: 'Furniture', href: '/lots?category=furniture' },
      { text: 'Gilt bronze', href: '/lots?search=Gilt%20bronze' },
      { text: 'Glass', href: '/lots?category=glass' },
    ]);
  });

  it('shows every word once and mixes the two kinds', () => {
    const texts = read([
      ['Steel', 'Glass'],
      ['Steel', 'Ebony'],
      ['Gold', 'Brass'],
    ]).map(({ text }) => text);
    expect(texts.toSorted()).toEqual(['Brass', 'Ebony', 'Furniture', 'Glass', 'Gold', 'Steel']);
    expect(Math.abs(texts.indexOf('Furniture') - texts.indexOf('Glass'))).toBeGreaterThan(1);
  });
});
