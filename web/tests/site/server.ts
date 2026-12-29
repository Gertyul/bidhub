import { readFileSync } from 'node:fs';
import type { Page } from '@playwright/test';
import type { components } from '../../src/shared/api/schema';

type Schemas = components['schemas'];
export type Lot = Schemas['PublicLotSummary'];

const asset = (name: string) => readFileSync(new URL(`../../storybook-assets/lots/${name}`, import.meta.url));

const objects = ['globe-table', 'helmet', 'leaf-lamp', 'candelabrum'];
const homes = ['furniture', 'arms-and-armour', 'lighting', 'lighting'];
const hour = 3_600_000;

const makePhoto = (index: number, name: string) => ({
  id: `photo-${index}`,
  kind: 'Cutout' as const,
  sources: [{ url: `/api/photos/${name}.webp?lot=${index}`, width: 640, height: 1280 }],
  normalMapUrl: null,
});

const makeLot = (index: number): Lot => {
  const startsAt = Date.now() + (index + 5) * hour;
  return {
    id: `lot-${index + 1}`,
    number: index + 1,
    title: `Test lot ${index + 1}`,
    category: homes[index % homes.length] ?? 'furniture',
    attributes: { type: index % 8 === 0 ? 'Chair' : 'Table', material: 'Walnut', year: 1812 },
    photo: makePhoto(index + 1, objects[index % objects.length] ?? 'helmet'),
    startPriceCents: (index + 1) * 10_000,
    startsAt: new Date(startsAt).toISOString(),
    endsAt: new Date(startsAt + 48 * hour).toISOString(),
  };
};

export const makeLots = (count: number) => Array.from({ length: count }, (_, index) => makeLot(index));

const categories: Schemas['CategoryResponse'][] = [
  {
    key: 'furniture',
    name: 'Furniture',
    attributes: [
      {
        key: 'type',
        name: 'Type',
        type: 'Choice',
        required: true,
        minimum: null,
        maximum: null,
        maximumLength: null,
        options: ['Chair', 'Table'],
      },
      {
        key: 'year',
        name: 'Year',
        type: 'Number',
        required: false,
        minimum: 1000,
        maximum: 2100,
        maximumLength: null,
        options: null,
      },
    ],
  },
];

const orders: Record<string, (a: Lot, b: Lot) => number> = {
  PriceDesc: (a, b) => b.startPriceCents - a.startPriceCents,
  PriceAsc: (a, b) => a.startPriceCents - b.startPriceCents,
};

const answerSearch = (lots: Lot[], query: URLSearchParams): Schemas['LotCatalogue'] => {
  const search = query.get('search')?.toLowerCase() ?? '';
  const found = lots.filter(
    ({ title, startPriceCents, attributes }) =>
      title.toLowerCase().includes(search) &&
      startPriceCents >= Number(query.get('minPriceCents') ?? 0) &&
      startPriceCents <= Number(query.get('maxPriceCents') ?? Infinity) &&
      (!query.has('attributes.type') || attributes.type === query.get('attributes.type')),
  );
  const category = query.get('category');
  const chosen = category ? found.filter((lot) => lot.category === category) : found;
  const sorted = chosen.toSorted(orders[query.get('sort') ?? ''] ?? (() => 0));
  const page = Number(query.get('page') ?? 1);
  const pageSize = Number(query.get('pageSize') ?? 24);
  return {
    items: sorted.slice((page - 1) * pageSize, page * pageSize),
    page,
    pageSize,
    total: chosen.length,
    categories: [...new Set(found.map((lot) => lot.category))].map((key) => ({
      key,
      count: found.filter((lot) => lot.category === key).length,
    })),
  };
};

type ServerOptions = { description?: string; photos?: number };

export const serve = async (
  page: Page,
  lots: Lot[],
  { description = '', photos = 1 }: ServerOptions = {},
) => {
  await page.route('**/api/photos/*', (route) =>
    route.fulfill({
      contentType: 'image/webp',
      body: asset(new URL(route.request().url()).pathname.split('/').at(-1) ?? ''),
    }),
  );
  await page.route('**/api/categories', (route) => route.fulfill({ json: categories }));
  await page.route('**/api/lots?*', (route) =>
    route.fulfill({ json: answerSearch(lots, new URL(route.request().url()).searchParams) }),
  );
  await page.route('**/api/lots/*', (route) => {
    const id = new URL(route.request().url()).pathname.split('/').at(-1);
    const lot = lots.find((known) => known.id === id);
    if (!lot) return route.fulfill({ status: 404, json: {} });
    const { photo, ...rest } = lot;
    return route.fulfill({
      json: {
        ...rest,
        description,
        photos: photo
          ? Array.from({ length: photos }, (_, index) =>
              index === 0 ? photo : makePhoto(100 + index, objects[index % objects.length] ?? 'helmet'),
            )
          : [],
      } satisfies Schemas['PublicLotDetails'],
    });
  });
};

export const openHome = async (page: Page, lotCount = 20) => {
  await serve(page, makeLots(lotCount));
  await page.goto('/');
  await page.getByRole('heading', { level: 1, name: 'Test lot 1' }).waitFor();
};

export const openCard = (page: Page, title: string) =>
  page.getByRole('link', { name: title, exact: true }).click({ position: { x: 8, y: 8 } });
