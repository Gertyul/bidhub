import type { LotImage, LotStatus, LotSummary } from '@/entities/lot/lot';
import armchair from './lots/armchair-dark.webp';
import armchairSmall from './lots/armchair-dark-small.webp';
import candelabrumNormal from './lots/candelabrum-normal.webp';
import candelabrumSmall from './lots/candelabrum-small.webp';
import candelabrum from './lots/candelabrum.webp';
import globeTableNormal from './lots/globe-table-normal.webp';
import globeTableSmall from './lots/globe-table-small.webp';
import globeTable from './lots/globe-table.webp';
import helmetNormal from './lots/helmet-normal.webp';
import helmetSmall from './lots/helmet-small.webp';
import helmet from './lots/helmet.webp';
import leafLampNormal from './lots/leaf-lamp-normal.webp';
import leafLampSmall from './lots/leaf-lamp-small.webp';
import leafLamp from './lots/leaf-lamp.webp';
import quilt from './lots/quilt-patterned.webp';
import quiltSmall from './lots/quilt-patterned-small.webp';
import teapot from './lots/teapot-white.webp';
import teapotSmall from './lots/teapot-white-small.webp';

const dollars = (amount: number) => amount * 100;

export const endsIn = (seconds: number) => Date.now() + seconds * 1000;

export const live = (
  seconds: number,
  standing: 'watching' | 'leading' | 'outbid' = 'watching',
): LotStatus => ({ phase: 'live', standing, endsAt: endsIn(seconds), paddle: 117 });

const lot = (
  number: number,
  title: string,
  description: string,
  image: LotImage,
  hue: string,
  price: number,
  bidCount: number,
  estimate: [number, number],
  status: LotStatus,
): LotSummary => ({
  number,
  title,
  description,
  image,
  hue,
  priceCents: dollars(price),
  bidCount,
  estimateCents: { low: dollars(estimate[0]), high: dollars(estimate[1]) },
  status,
});

export const lots = {
  globeTable: lot(
    14,
    'Globe work table',
    'A sewing table that opens like a globe, with a mirrored interior and fitted compartments.',
    {
      kind: 'cutout',
      src: globeTable,
      smallSrc: globeTableSmall,
      normalSrc: globeTableNormal,
      alt: 'Globe-shaped walnut table on three curved legs with gilt heads',
    },
    '#152a2c',
    48_500,
    23,
    [41_000, 63_000],
    live(312),
  ),
  helmet: lot(
    9,
    'Etched helmet',
    'A steel helmet from Saxony with a pivoting visor.',
    {
      kind: 'cutout',
      src: helmet,
      smallSrc: helmetSmall,
      normalSrc: helmetNormal,
      alt: 'Etched steel helmet with a closed visor',
    },
    '#1b2228',
    31_000,
    17,
    [26_000, 40_000],
    live(738, 'leading'),
  ),
  leafLamp: lot(
    22,
    'Autumn leaf lamp',
    'A spherical shade of leaded glass leaves on a slender bronze stem.',
    {
      kind: 'cutout',
      src: leafLamp,
      smallSrc: leafLampSmall,
      normalSrc: leafLampNormal,
      alt: 'Table lamp with a round leaded glass shade',
    },
    '#2a1712',
    86_000,
    41,
    [73_000, 112_000],
    live(96, 'outbid'),
  ),
  candelabrum: lot(
    46,
    'Parrot candelabrum',
    'A parrot looks down through three candle arms that grow from a single tree trunk.',
    {
      kind: 'cutout',
      src: candelabrum,
      smallSrc: candelabrumSmall,
      normalSrc: candelabrumNormal,
      alt: 'Gilt bronze candelabrum shaped as a tree with a parrot',
    },
    '#2a1e0a',
    52_000,
    0,
    [44_000, 68_000],
    { phase: 'upcoming', startsLabel: 'Tomorrow, 6:10 PM' },
  ),
  teapot: lot(
    72,
    'Silver teapot',
    'A Cleveland silver teapot with moonstones and an ebony handle.',
    {
      kind: 'photo',
      src: teapot,
      smallSrc: teapotSmall,
      alt: 'Silver teapot with an ebony handle on a white background',
    },
    '#1b2228',
    2_400,
    12,
    [2_000, 3_000],
    live(1530),
  ),
  armchair: lot(
    44,
    'Green velvet armchair',
    'A low armchair with inlaid brass and wood along the rail, in green velvet.',
    {
      kind: 'photo',
      src: armchair,
      smallSrc: armchairSmall,
      alt: 'Green velvet armchair with an inlaid wooden frame on a dark background',
    },
    '#16240f',
    14_000,
    8,
    [12_000, 18_000],
    live(738, 'outbid'),
  ),
  quilt: lot(
    81,
    'Crazy quilt',
    'Silk, ribbon, lace and velvet patches joined with embroidery in Watertown, New York.',
    {
      kind: 'photo',
      src: quilt,
      smallSrc: quiltSmall,
      alt: 'Square quilt of irregular bright silk patches',
    },
    '#241d12',
    3_150,
    19,
    [3_000, 5_000],
    live(96, 'leading'),
  ),
} satisfies Record<string, LotSummary>;
