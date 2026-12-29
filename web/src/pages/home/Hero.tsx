import { LotScene } from '@/entities/lot/LotScene';
import type { LotList } from '@/entities/lot/queries';
import { Thumbnail } from '@/entities/lot/Thumbnail';
import type { UpcomingLot } from '@/entities/lot/upcoming';
import { paths } from '@/shared/lib/paths';
import { ButtonLink } from '@/shared/ui/Button';
import './Strip.css';
import { preloadLot, useLotChange } from './useLotChange';

const stripCount = 6;

type StripProps = {
  lots: UpcomingLot[];
  total: number;
  shownId: string;
  onShow: (id: string) => void;
  onIntent: (lot: UpcomingLot) => void;
};

function Strip({ lots, total, shownId, onShow, onIntent }: StripProps) {
  return (
    <div className="hero-strip">
      <p className="hero-strip__label">
        <b>Up next</b>
        <span>{total === 1 ? '1 lot' : `${total} lots`}</span>
      </p>
      <ul className="hero-strip__film">
        {lots.map((lot) => (
          <li key={lot.id}>
            <button
              type="button"
              aria-pressed={lot.id === shownId}
              onPointerEnter={() => onIntent(lot)}
              onFocus={() => onIntent(lot)}
              onClick={() => onShow(lot.id)}
            >
              <Thumbnail src={lot.thumbnailSrc} deferred />
              <span>
                <b>{lot.title}</b>
                <span className="type-figures block">{lot.startsLabel}</span>
              </span>
            </button>
          </li>
        ))}
      </ul>
    </div>
  );
}

export function Hero({ data }: { data: LotList }) {
  const { lot, chosenId, phase, choose } = useLotChange(data.lots);
  if (!lot) return null;

  return (
    <LotScene
      lot={lot}
      image={lot.image}
      label="Opening next"
      trail={
        <>
          <span>{lot === data.lots[0] ? 'Opening next' : 'Opening soon'}</span>
          <span>Lot {lot.number}</span>
        </>
      }
      serverOffsetMs={data.serverOffsetMs}
      phase={phase}
      action={
        <ButtonLink to={paths.lot(lot.id)} className="hero__action">
          View the lot
        </ButtonLink>
      }
    >
      {data.lots.length > 1 && (
        <Strip
          lots={data.lots.slice(0, stripCount)}
          total={data.total}
          shownId={chosenId}
          onShow={choose}
          onIntent={(next) => void preloadLot(next)}
        />
      )}
    </LotScene>
  );
}
