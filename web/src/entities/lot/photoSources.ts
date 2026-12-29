import type { components } from '@/shared/api/schema';

type Photo = components['schemas']['PhotoResponse'];

export const stageEdge = 1280;
export const cardEdge = 640;
export const thumbnailEdge = 320;
export const compactStage = '(max-width: 900px)';

export const pickSource = ({ sources }: Pick<Photo, 'sources'>, edge: number) =>
  (sources.find(({ width, height }) => Math.max(width, height) >= edge) ?? sources.at(-1))?.url ?? '';
