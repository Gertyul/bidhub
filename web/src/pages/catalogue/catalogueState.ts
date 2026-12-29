import { categoryKeys, type CategoryKey } from '@/entities/lot/categories';
import type { AttributeFilters, LotSearch } from '@/entities/lot/queries';

export const maximumPrice = 1_000_000;
export const pageSize = 24;
const maximumPage = 1000;
export const maximumSearchLength = 100;

export const sorts = [
  { value: 'starting', label: 'Starting soon', api: 'StartingSoon' },
  { value: 'newest', label: 'Newest first', api: 'Newest' },
  { value: 'price-asc', label: 'Lowest price', api: 'PriceAsc' },
  { value: 'price-desc', label: 'Highest price', api: 'PriceDesc' },
] as const;

export type SortKey = (typeof sorts)[number]['value'];

export type CatalogueState = {
  search: string;
  category: CategoryKey | null;
  sort: SortKey;
  minPrice: number | null;
  maxPrice: number | null;
  attributes: AttributeFilters;
  page: number;
};

export const emptyState: CatalogueState = {
  search: '',
  category: null,
  sort: 'starting',
  minPrice: null,
  maxPrice: null,
  attributes: {},
  page: 1,
};

const attributePrefix = 'attributes.';
const attributeName = /^attributes\.[a-zA-Z]{1,40}(\.from|\.to)?$/;

const readWhole = (text: string | null, minimum: number, maximum: number) => {
  if (!text || !/^\d{1,9}$/.test(text)) return null;
  const value = Number(text);
  return value >= minimum && value <= maximum ? value : null;
};

const hasLetters = (text: string) => /[\p{L}\p{N}]/u.test(text);

export const readState = (params: URLSearchParams): CatalogueState => {
  const category = categoryKeys.find((key) => key === params.get('category')) ?? null;
  const search = (params.get('search') ?? '').trim().slice(0, maximumSearchLength);
  return {
    search: hasLetters(search) ? search : '',
    category,
    sort: sorts.find(({ value }) => value === params.get('sort'))?.value ?? 'starting',
    minPrice: readWhole(params.get('minPrice'), 0, maximumPrice),
    maxPrice: readWhole(params.get('maxPrice'), 0, maximumPrice),
    attributes: category
      ? Object.fromEntries([...params].filter(([name, value]) => attributeName.test(name) && value))
      : {},
    page: readWhole(params.get('page'), 1, maximumPage) ?? 1,
  };
};

export const writeState = (state: CatalogueState) => {
  const params = new URLSearchParams();
  if (state.search) params.set('search', state.search);
  if (state.category) params.set('category', state.category);
  if (state.sort !== 'starting') params.set('sort', state.sort);
  if (state.minPrice !== null) params.set('minPrice', String(state.minPrice));
  if (state.maxPrice !== null) params.set('maxPrice', String(state.maxPrice));
  if (state.category) {
    for (const [name, value] of Object.entries(state.attributes)) if (value) params.set(name, value);
  }
  if (state.page > 1) params.set('page', String(state.page));
  return params;
};

export const toLotSearch = (state: CatalogueState): LotSearch => ({
  sort: sorts.find(({ value }) => value === state.sort)?.api ?? 'StartingSoon',
  pageSize,
  page: state.page,
  ...(state.search && { search: state.search }),
  ...(state.category && { category: state.category }),
  ...(state.minPrice !== null && { minPriceCents: state.minPrice * 100 }),
  ...(state.maxPrice !== null && { maxPriceCents: state.maxPrice * 100 }),
});

export const attributeKey = (key: string, bound?: 'from' | 'to') =>
  `${attributePrefix}${key}${bound ? `.${bound}` : ''}`;

export const countPanelFilters = ({ minPrice, maxPrice, attributes }: CatalogueState) =>
  (minPrice === null ? 0 : 1) + (maxPrice === null ? 0 : 1) + Object.keys(attributes).length;

export const listPages = (page: number, pages: number): (number | 'gap')[] => {
  const near = [1, page - 1, page, page + 1, pages].filter((value) => value >= 1 && value <= pages);
  const shown = [...new Set(near)].sort((a, b) => a - b);
  return shown.flatMap((value, index) => {
    const previous = shown[index - 1];
    return previous !== undefined && value - previous > 1 ? ['gap' as const, value] : [value];
  });
};
