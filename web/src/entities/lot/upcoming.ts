import type { components } from '@/shared/api/schema';
import { formatStart } from '@/shared/lib/time';
import { findCategory } from './categories';
import type { LotImage, LotSummary } from './lot';
import { cardEdge, pickSource, stageEdge, thumbnailEdge } from './photoSources';

type Photo = components['schemas']['PhotoResponse'];
type PublicLot = components['schemas']['PublicLotSummary'];

export type UpcomingLot = LotSummary & {
  id: string;
  category: string;
  materials: string[];
  thumbnailSrc: string | null;
  startsAt: number;
  startsLabel: string;
};

export const toLotImage = (photo: Photo, alt: string): LotImage => {
  const [size] = photo.sources;
  const image = {
    src: pickSource(photo, stageEdge),
    smallSrc: pickSource(photo, cardEdge),
    alt,
    ratio: size ? size.width / size.height : 1,
  };
  return photo.kind === 'Cutout'
    ? { ...image, kind: 'cutout', normalSrc: photo.normalMapUrl }
    : { ...image, kind: 'photo' };
};

const describedAttributes = ['origin', 'maker', 'material', 'technique', 'stone', 'year'];

const describeAttributes = (attributes: PublicLot['attributes']) =>
  describedAttributes
    .map((key) => attributes[key])
    .filter((value) => value !== undefined && value !== 'None')
    .join(' · ');

const materialAttributes = ['material', 'stone', 'metal'];

const listMaterials = (attributes: PublicLot['attributes']) =>
  materialAttributes
    .map((key) => attributes[key])
    .filter((value) => typeof value === 'string' && value !== 'None')
    .flatMap((value) => String(value).split(/,| and /))
    .map((name) => name.trim())
    .filter(Boolean)
    .map((name) => name.charAt(0).toUpperCase() + name.slice(1));

export const toUpcomingLot = (lot: PublicLot, serverNow: number): UpcomingLot => {
  const startsAt = Date.parse(lot.startsAt);
  const startsLabel = formatStart(startsAt, serverNow);
  return {
    id: lot.id,
    number: lot.number,
    title: lot.title,
    category: lot.category,
    description: describeAttributes(lot.attributes),
    materials: listMaterials(lot.attributes),
    image: lot.photo && toLotImage(lot.photo, lot.title),
    thumbnailSrc: lot.photo && pickSource(lot.photo, thumbnailEdge),
    hue: findCategory(lot.category).hue,
    priceCents: lot.startPriceCents,
    startsAt,
    startsLabel,
    status: { phase: 'upcoming', startsLabel },
  };
};

type LotPhoto = { image: LotImage; thumbnailSrc: string };

export type LotDetails = Omit<UpcomingLot, 'materials' | 'image' | 'thumbnailSrc' | 'status'> & {
  story: string | null;
  attributes: PublicLot['attributes'];
  photos: LotPhoto[];
  endsAt: number;
};

export const toLotDetails = (
  lot: components['schemas']['PublicLotDetails'],
  serverNow: number,
): LotDetails => {
  const startsAt = Date.parse(lot.startsAt);
  return {
    id: lot.id,
    number: lot.number,
    title: lot.title,
    category: lot.category,
    description: describeAttributes(lot.attributes),
    story: lot.description,
    attributes: lot.attributes,
    photos: lot.photos.map((photo, index) => ({
      image: toLotImage(photo, index === 0 ? lot.title : `${lot.title}, photo ${index + 1}`),
      thumbnailSrc: pickSource(photo, thumbnailEdge),
    })),
    hue: findCategory(lot.category).hue,
    priceCents: lot.startPriceCents,
    startsAt,
    endsAt: Date.parse(lot.endsAt),
    startsLabel: formatStart(startsAt, serverNow),
  };
};
