import type { operations } from '@/shared/api/schema';

type SearchQuery = NonNullable<operations['searchLots']['parameters']['query']>;

export type CategoryKey = NonNullable<SearchQuery['category']>;

type Category = { name: string; hue: string };

export const categories: Record<CategoryKey, Category> = {
  furniture: { name: 'Furniture', hue: '#2b130c' },
  lighting: { name: 'Lighting', hue: '#241d12' },
  ceramics: { name: 'Ceramics', hue: '#122a22' },
  glass: { name: 'Glass', hue: '#16240f' },
  instruments: { name: 'Instruments', hue: '#152a2c' },
  'clocks-and-watches': { name: 'Clocks and watches', hue: '#2b141c' },
  'jewels-and-objects': { name: 'Jewels and objects', hue: '#121a3c' },
  'arms-and-armour': { name: 'Arms and armour', hue: '#1b2228' },
};

export const categoryKeys = Object.keys(categories) as CategoryKey[];

const unknownCategory: Category = { name: 'Other', hue: '#14191a' };

export const findCategory = (key: string): Category =>
  Object.hasOwn(categories, key) ? categories[key as CategoryKey] : unknownCategory;
