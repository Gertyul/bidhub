import { useQuery } from '@tanstack/react-query';
import { arrangeLots } from '@/entities/lot/gridRhythm';
import { LotCard } from '@/entities/lot/LotCard';
import { lotsQuery } from '@/entities/lot/queries';
import type { LotDetails } from '@/entities/lot/upcoming';
import { paths } from '@/shared/lib/paths';
import { revealCalmly, revealLot } from '@/shared/lib/reveal';

const shownCount = 4;
const candidates = lotsQuery({ sort: 'StartingSoon', pageSize: 20 });

export function MoreLots({ lot }: { lot: LotDetails }) {
  const { data } = useQuery(candidates);
  const others = data?.lots.filter(({ id }) => id !== lot.id) ?? [];
  const similar = others.filter(({ category }) => category === lot.category);
  const rest = others.filter(({ category }) => category !== lot.category);
  const shown = [...similar, ...rest].slice(0, shownCount);
  if (shown.length === 0) return null;
  const sizes = arrangeLots(shown);

  return (
    <section className="page-section" aria-labelledby="more-title">
      <div ref={revealCalmly} className="page-heading">
        <h2 id="more-title" className="type-display">
          More to see
        </h2>
      </div>
      <div className="lot-grid">
        {shown.map((other, index) => (
          <LotCard
            key={other.id}
            ref={revealLot}
            lot={other}
            size={sizes[index] ?? 'standard'}
            href={paths.lot(other.id)}
            photoLoading="deferred"
          />
        ))}
      </div>
    </section>
  );
}
