import { cardEdge, compactStage, pickSource, stageEdge } from '@/entities/lot/photoSources';
import type { components } from '@/shared/api/schema';
import { startFirstRequest } from '@/shared/api/firstRequest';

type Schemas = components['schemas'];

const loadPhoto = (photo: Schemas['PhotoResponse'] | null | undefined, edge: number, anonymous: boolean) => {
  if (!photo) return;
  const image = new Image();
  image.fetchPriority = 'high';
  if (anonymous) image.crossOrigin = 'anonymous';
  image.src = pickSource(photo, edge);
};

const readJson = async <T>(path: string) => {
  const response = await startFirstRequest(path);
  if (!response.ok) throw new Error(`The server answered ${response.status}.`);
  return (await response.json()) as T;
};

const startPage = async ({ pathname, search }: Location) => {
  const sceneEdge = window.matchMedia(compactStage).matches ? cardEdge : stageEdge;
  if (pathname === '/') {
    const { items } = await readJson<Schemas['LotCatalogue']>('/api/lots?sort=StartingSoon&pageSize=20');
    loadPhoto(items[0]?.photo, sceneEdge, true);
  } else if (pathname === '/lots' && !search) {
    const { items } = await readJson<Schemas['LotCatalogue']>(
      '/api/lots?sort=StartingSoon&pageSize=24&page=1',
    );
    loadPhoto(items[0]?.photo, cardEdge, false);
  } else if (/^\/lots\/[\w-]+$/.test(pathname)) {
    const { photos } = await readJson<Schemas['PublicLotDetails']>(`/api${pathname}`);
    loadPhoto(photos[0], sceneEdge, true);
  }
};

startPage(window.location).catch(() => undefined);
