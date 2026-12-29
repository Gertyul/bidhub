import type { LotImage } from './lot';
import type { LotCardSize } from './LotCard';

type Fitted = { image: LotImage | null };

const templates: LotCardSize[][] = [
  ['xl', 'tall', 'standard', 'standard'],
  ['standard', 'standard', 'wide'],
  ['tall', 'xl', 'standard', 'standard'],
  ['wide', 'standard', 'standard'],
];

const alternatives: LotCardSize[][] = [
  ['tall', 'tall', 'xl'],
  ['tall', 'tall', 'wide', 'wide'],
  ['xl', 'xl'],
];

const awkwardRest = new Set([1, 2, 5]);

const templateLoyalty = 3;
const photoWeight = 3;
const portraitBelow = 0.85;
const landscapeAbove = 1.15;

const spans = { standard: [1, 1], tall: [1, 2], wide: [2, 1], xl: [2, 2] } as const;

const fillsRows = (sizes: LotCardSize[], columns: number) => {
  const taken = new Set<number>();
  const cellsFor = (start: number, [width, height]: readonly [number, number]) =>
    (start % columns) + width > columns
      ? undefined
      : Array.from(
          { length: width * height },
          (_, index) => start + (index % width) + Math.floor(index / width) * columns,
        );
  for (const size of sizes) {
    for (let start = 0; ; start += 1) {
      const cells = cellsFor(start, spans[size]);
      if (!cells || cells.some((cell) => taken.has(cell))) continue;
      cells.forEach((cell) => taken.add(cell));
      break;
    }
  }
  return Math.max(...taken) + 1 === taken.size && taken.size % columns === 0;
};

const permute = (sizes: LotCardSize[]): LotCardSize[][] =>
  sizes.length < 2
    ? [sizes]
    : sizes.flatMap((size, index) =>
        permute(sizes.filter((_, other) => other !== index)).map((rest) => [size, ...rest]),
      );

const fitOf = (size: LotCardSize, { image }: Fitted) => {
  if (!image) return 0;
  const ratio = image.ratio ?? 1;
  const weight = image.kind === 'photo' ? photoWeight : 1;
  if (size === 'xl') return weight;
  if (ratio < portraitBelow) return weight * (size === 'tall' ? 2 : size === 'wide' ? -2 : 0);
  if (ratio > landscapeAbove) return weight * (size === 'wide' ? 2 : size === 'tall' ? -2 : 0);
  return size === 'tall' ? -weight : 0;
};

const orders = new Map<LotCardSize[], LotCardSize[][]>();

const ordersOf = (template: LotCardSize[]) => {
  const known = orders.get(template);
  if (known) return known;
  const unique = new Map(permute(template).map((order) => [order.join(), order]));
  const filling = [...unique.values()].filter((order) => fillsRows(order, 4) && fillsRows(order, 2));
  const result = filling.length > 0 ? filling : [template];
  orders.set(template, result);
  return result;
};

const fitBlock = (template: LotCardSize[], lots: Fitted[]) => {
  const candidates = [template, ...alternatives.filter(({ length }) => length === template.length)];
  let best = { score: -Infinity, order: template };
  for (const candidate of candidates) {
    for (const order of ordersOf(candidate)) {
      const fit = order.reduce((sum, size, index) => sum + fitOf(size, lots[index] ?? { image: null }), 0);
      const score = fit + (candidate === template ? templateLoyalty : 0) + (order === template ? 0.5 : 0);
      if (score > best.score) best = { score, order };
    }
  }
  return best.order;
};

const pickTemplate = (index: number, rest: number): LotCardSize[] => {
  if (rest === 1) return ['wide'];
  if (rest === 2) return ['wide', 'wide'];
  const near = [templates[index % templates.length] ?? [], templates[(index + 1) % templates.length] ?? []];
  const fitting = near.filter(({ length }) => length <= rest);
  return (
    fitting.find(({ length }) => !awkwardRest.has(rest - length)) ??
    fitting.find(({ length }) => length === 3) ??
    []
  );
};

export const arrangeLots = (lots: Fitted[]): LotCardSize[] => {
  const sizes: LotCardSize[] = [];
  for (let index = 0; sizes.length < lots.length; index += 1) {
    const template = pickTemplate(index, lots.length - sizes.length);
    sizes.push(...fitBlock(template, lots.slice(sizes.length, sizes.length + template.length)));
  }
  return sizes;
};
