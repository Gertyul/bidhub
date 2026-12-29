import { LotCard } from '@/entities/lot/LotCard';
import type { UpcomingLot } from '@/entities/lot/upcoming';
import { paths } from '@/shared/lib/paths';
import { revealCalmly, revealLot } from '@/shared/lib/reveal';
import { ButtonLink } from '@/shared/ui/Button';
import { arrangeLots } from '@/entities/lot/gridRhythm';
import { SectionHeading } from './SectionHeading';

export function LaterLots({ lots, total }: { lots: UpcomingLot[]; total: number }) {
  const sizes = arrangeLots(lots);

  return (
    <section className="page-section" aria-labelledby="later-title">
      <SectionHeading id="later-title" title="Later in the season">
        More lots already checked and scheduled.
      </SectionHeading>
      <div className="lot-grid">
        {lots.map((lot, index) => (
          <LotCard
            key={lot.id}
            ref={revealLot}
            lot={lot}
            size={sizes[index] ?? 'standard'}
            href={paths.lot(lot.id)}
            photoLoading="deferred"
          />
        ))}
      </div>
      <div ref={revealCalmly} className="mt-9 grid justify-items-center">
        <ButtonLink to={paths.lots}>{total === 1 ? 'See the lot' : `See all ${total} lots`}</ButtonLink>
      </div>
    </section>
  );
}
