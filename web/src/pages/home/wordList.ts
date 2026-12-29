import { categories, categoryKeys } from '@/entities/lot/categories';
import type { LotList } from '@/entities/lot/queries';
import type { UpcomingLot } from '@/entities/lot/upcoming';
import { paths } from '@/shared/lib/paths';

export type BrowseWord = { text: string; href: string };

const materialsLimit = 12;

export const listBrowseWords = (counts: LotList['categories'], lots: Pick<UpcomingLot, 'materials'>[]) => {
  const names = categoryKeys
    .filter((key) => counts.some((category) => category.key === key && category.count > 0))
    .map((key): BrowseWord => ({ text: categories[key].name, href: paths.category(key) }));
  const taken = new Set(names.map(({ text }) => text));
  const materials = [...new Set(lots.flatMap((lot) => lot.materials))]
    .filter((text) => !taken.has(text))
    .slice(0, materialsLimit)
    .map((text): BrowseWord => ({ text, href: paths.searchFor(text) }));
  const [longer, shorter] = names.length > materials.length ? [names, materials] : [materials, names];
  return longer.flatMap((word, index) => {
    const from = Math.round((index * shorter.length) / longer.length);
    const to = Math.round(((index + 1) * shorter.length) / longer.length);
    return [word, ...shorter.slice(from, to)];
  });
};
