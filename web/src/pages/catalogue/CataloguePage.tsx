import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useCallback, useId, useState } from 'react';
import { useSearchParams } from 'react-router';
import { categories, categoryKeys, type CategoryKey } from '@/entities/lot/categories';
import { arrangeLots } from '@/entities/lot/gridRhythm';
import { LotCard, LotCardSkeleton, type LotCardSize } from '@/entities/lot/LotCard';
import { categoriesQuery, lotsQuery } from '@/entities/lot/queries';
import { ApiError } from '@/shared/api/client';
import { cx } from '@/shared/lib/cx';
import { paths } from '@/shared/lib/paths';
import { revealLot } from '@/shared/lib/reveal';
import { usePageTitle } from '@/shared/lib/usePageTitle';
import { Button } from '@/shared/ui/Button';
import { CountBadge } from '@/shared/ui/CountBadge';
import { EmptyState } from '@/shared/ui/EmptyState';
import { NativeSelect } from '@/shared/ui/NativeSelect';
import './CataloguePage.css';
import {
  countPanelFilters,
  emptyState,
  pageSize,
  readState,
  sorts,
  toLotSearch,
  writeState,
  type CatalogueState,
  type SortKey,
} from './catalogueState';
import { FilterPanel } from './FilterPanel';
import { Pagination } from './Pagination';
import { SearchField } from './SearchField';

const skeletonSizes: LotCardSize[] = ['xl', 'tall', 'standard', 'standard', 'standard', 'standard', 'wide'];

const countLots = (total: number) => (total === 1 ? '1 lot' : `${total.toLocaleString('en-US')} lots`);

export function CataloguePage() {
  const [params, setParams] = useSearchParams();
  const state = readState(params);
  const panelId = useId();
  const panelFilters = countPanelFilters(state);
  const [panelOpen, setPanelOpen] = useState(panelFilters > 0);
  const { data: definitions } = useQuery(categoriesQuery);
  const { data, error, isPending, isPaused, isFetching, isPlaceholderData, refetch } = useQuery({
    ...lotsQuery(toLotSearch(state), state.attributes),
    placeholderData: keepPreviousData,
  });
  const address = writeState(state).toString();
  const [firstAddress] = useState(address);
  const [touched, setTouched] = useState(false);
  if (!touched && address !== firstAddress) setTouched(true);
  const [shownAddress, setShownAddress] = useState(address);
  if (!isPlaceholderData && shownAddress !== address) setShownAddress(address);

  usePageTitle(state.category ? categories[state.category].name : 'Catalogue');

  const change = useCallback(
    (update: Partial<CatalogueState>, replace = false) =>
      setParams((current) => writeState({ ...readState(current), page: 1, ...update }), {
        replace,
        preventScrollReset: true,
        flushSync: true,
      }),
    [setParams],
  );
  const search = useCallback((text: string) => change({ search: text }, true), [change]);
  const chooseCategory = (category: CategoryKey | null) => change({ category, attributes: {} });
  const clear = () =>
    setParams(writeState({ ...emptyState, sort: state.sort }), { preventScrollReset: true, flushSync: true });

  const filtered = state.search !== '' || state.category !== null || panelFilters > 0;
  const counts = data?.categories ?? [];
  const everything = counts.reduce((sum, { count }) => sum + count, 0);
  const pages = data ? Math.ceil(data.total / pageSize) : 0;
  const hrefOf = (page: number) => {
    const query = writeState({ ...state, page }).toString();
    return query ? `${paths.lots}?${query}` : paths.lots;
  };

  const renderResults = () => {
    if (data) {
      if (data.lots.length === 0) {
        if (data.total > 0) {
          return (
            <EmptyState
              title="There are no lots on this page"
              action={<Button onClick={() => change({ page: 1 })}>Go to the first page</Button>}
            />
          );
        }
        return filtered ? (
          <EmptyState
            title="Nothing matches that"
            description="Try fewer words or remove a filter."
            action={<Button onClick={clear}>Clear search and filters</Button>}
          />
        ) : (
          <EmptyState
            title="The next sale is being prepared"
            description="New lots appear here as soon as a moderator approves them."
          />
        );
      }
      const sizes = arrangeLots(data.lots);
      return (
        <div
          key={shownAddress}
          className={cx('lot-grid', touched && !isPlaceholderData && 'lot-grid--fresh')}
          aria-busy={isPlaceholderData || undefined}
        >
          {data.lots.map((lot, index) => (
            <LotCard
              key={lot.id}
              ref={revealLot}
              lot={lot}
              size={sizes[index] ?? 'standard'}
              href={paths.lot(lot.id)}
              photoLoading={index === 0 ? 'first' : 'deferred'}
            />
          ))}
        </div>
      );
    }
    if (isPaused) {
      return (
        <EmptyState
          title="You are offline"
          description="The lots will load as soon as the connection is back."
        />
      );
    }
    if (isPending) {
      return (
        <div className="lot-grid">
          {skeletonSizes.map((size, index) => (
            <LotCardSkeleton key={index} size={size} />
          ))}
        </div>
      );
    }
    const refused = error instanceof ApiError && error.status === 400;
    return (
      <EmptyState
        title={refused ? 'These filters do not work' : 'The lots did not load'}
        description={
          refused
            ? 'The address may be old or typed by hand.'
            : 'The server did not answer. Try again in a moment.'
        }
        action={
          refused ? (
            <Button onClick={clear}>Clear search and filters</Button>
          ) : (
            <Button sending={isFetching} onClick={() => void refetch()}>
              Try again
            </Button>
          )
        }
      />
    );
  };

  return (
    <div className="catalogue">
      <div className="catalogue__heading">
        <h1 className="type-display">The catalogue</h1>
        <p role="status" className="type-figures">
          {data ? countLots(data.total) : ''}
        </p>
      </div>

      <div className="catalogue__tools">
        <SearchField value={state.search} onSearch={search} />
        <NativeSelect
          label="Sort by"
          hideLabel
          options={sorts.map(({ value, label }) => ({ value, label }))}
          value={state.sort}
          onValueChange={(value) => change({ sort: value as SortKey })}
        />
        <Button
          aria-expanded={panelOpen}
          aria-controls={panelId}
          onClick={() => setPanelOpen(!panelOpen)}
          className="group"
        >
          Filters
          {panelFilters > 0 && <CountBadge count={panelFilters} label="active" />}
        </Button>
      </div>

      <div role="group" aria-label="Category" className="category-chips">
        <button type="button" aria-pressed={!state.category} onClick={() => chooseCategory(null)}>
          All
          {data && <CountBadge count={everything} label="lots" selected={!state.category} />}
        </button>
        {categoryKeys.map((key) => {
          const selected = state.category === key;
          const count = counts.find((category) => category.key === key)?.count ?? 0;
          return (
            <button key={key} type="button" aria-pressed={selected} onClick={() => chooseCategory(key)}>
              {categories[key].name}
              {data && <CountBadge count={count} label="lots" selected={selected} />}
            </button>
          );
        })}
      </div>

      {panelOpen && (
        <FilterPanel
          id={panelId}
          state={state}
          attributes={definitions?.find(({ key }) => key === state.category)?.attributes ?? []}
          onChange={change}
        />
      )}

      {filtered && data && data.lots.length > 0 && (
        <button type="button" onClick={clear} className="catalogue__clear">
          Clear search and filters
        </button>
      )}

      <section aria-labelledby="results-title" className="catalogue__results">
        <h2 id="results-title" className="sr-only">
          Lots
        </h2>
        {renderResults()}
        {data && data.lots.length > 0 && <Pagination page={state.page} pages={pages} hrefOf={hrefOf} />}
      </section>
    </div>
  );
}
