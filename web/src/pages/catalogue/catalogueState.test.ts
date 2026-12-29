import { describe, expect, it } from 'vitest';
import { emptyState, listPages, readState, toLotSearch, writeState } from './catalogueState';

const read = (query: string) => readState(new URLSearchParams(query));

describe('catalogue address', () => {
  it('is empty for the first page without filters', () => {
    expect(writeState(emptyState).toString()).toBe('');
    expect(read('')).toEqual(emptyState);
  });

  it('keeps every filter', () => {
    const state = {
      search: 'cloisonné teapot',
      category: 'furniture',
      sort: 'price-desc',
      minPrice: 0,
      maxPrice: 5000,
      attributes: { 'attributes.type': 'Chair', 'attributes.year.from': '1800' },
      page: 3,
    } as const;
    expect(readState(writeState(state))).toEqual(state);
    expect(toLotSearch(state)).toEqual({
      sort: 'PriceDesc',
      pageSize: 24,
      page: 3,
      search: 'cloisonné teapot',
      category: 'furniture',
      minPriceCents: 0,
      maxPriceCents: 500_000,
    });
  });

  it('ignores values that the server would refuse', () => {
    expect(
      read('category=cars&sort=random&minPrice=-1&maxPrice=1e9&page=0&search=%3F%3F&attributes.type=Chair'),
    ).toEqual(emptyState);
    expect(read('category=glass&attributes.$where=1&attributes.a.b.c=1').attributes).toEqual({});
  });

  it('shortens a very long search', () => {
    expect(read(`search=${'a'.repeat(300)}`).search).toHaveLength(100);
  });
});

describe('listPages', () => {
  it('shows the ends, the neighbours and the gaps', () => {
    expect(listPages(1, 1)).toEqual([1]);
    expect(listPages(1, 3)).toEqual([1, 2, 3]);
    expect(listPages(6, 12)).toEqual([1, 'gap', 5, 6, 7, 'gap', 12]);
  });
});
