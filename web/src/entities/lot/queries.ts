import { queryOptions, type QueryClient } from '@tanstack/react-query';
import { api, ApiError, readServerOffset } from '@/shared/api/client';
import type { components, operations } from '@/shared/api/schema';
import { toLotDetails, toUpcomingLot, type LotDetails, type UpcomingLot } from './upcoming';

export type LotSearch = NonNullable<operations['searchLots']['parameters']['query']>;
export type AttributeFilters = Record<string, string>;
export type CategoryDefinition = components['schemas']['CategoryResponse'];

const soonestRefreshMs = 5_000;
const latestRefreshMs = 600_000;

const loadLots = async (search: LotSearch, attributes: AttributeFilters, signal: AbortSignal) => {
  const query = { ...search, ...attributes };
  const { data, response } = await api.GET('/api/lots', { params: { query }, signal });
  if (!data) throw new ApiError(response.status);
  const serverOffsetMs = readServerOffset(response);
  const serverNow = Date.now() + serverOffsetMs;
  return {
    lots: data.items.map((lot) => toUpcomingLot(lot, serverNow)),
    total: data.total,
    categories: data.categories,
    serverOffsetMs,
  };
};

export type LotList = Awaited<ReturnType<typeof loadLots>>;

export const refreshDelay = (data: Pick<LotList, 'lots' | 'serverOffsetMs'> | undefined, now: number) => {
  if (!data || data.lots.length === 0) return latestRefreshMs;
  const nextStart = Math.min(...data.lots.map(({ startsAt }) => startsAt));
  const untilStart = nextStart - (now + data.serverOffsetMs);
  return Math.min(latestRefreshMs, Math.max(soonestRefreshMs, untilStart + 1_000));
};

export const lotsQuery = (search: LotSearch, attributes: AttributeFilters = {}) =>
  queryOptions({
    queryKey: ['lots', 'list', search, attributes],
    queryFn: ({ signal }) => loadLots(search, attributes, signal),
    refetchInterval: ({ state }) => refreshDelay(state.data, Date.now()),
  });

const loadLot = async (id: string, signal: AbortSignal) => {
  const { data, response } = await api.GET('/api/lots/{id}', { params: { path: { id } }, signal });
  if (!data) throw new ApiError(response.status);
  const serverOffsetMs = readServerOffset(response);
  return { lot: toLotDetails(data, Date.now() + serverOffsetMs), serverOffsetMs };
};

export type LoadedLot = { lot: LotDetails; serverOffsetMs: number };

export const lotQuery = (id: string) =>
  queryOptions({ queryKey: ['lots', 'one', id], queryFn: ({ signal }) => loadLot(id, signal) });

export const findKnownLot = (client: QueryClient, id: string) => {
  for (const [, list] of client.getQueriesData<LotList>({ queryKey: ['lots', 'list'] })) {
    const lot = list?.lots.find((known: UpcomingLot) => known.id === id);
    if (list && lot) return { lot, serverOffsetMs: list.serverOffsetMs };
  }
  return undefined;
};

const loadCategories = async (signal: AbortSignal) => {
  const { data, response } = await api.GET('/api/categories', { signal });
  if (!data) throw new ApiError(response.status);
  return data;
};

export const categoriesQuery = queryOptions({
  queryKey: ['categories'],
  queryFn: ({ signal }) => loadCategories(signal),
  staleTime: Infinity,
});
