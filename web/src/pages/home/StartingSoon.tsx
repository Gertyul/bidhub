import type { CSSProperties } from 'react';
import { Link } from 'react-router';
import { OpensIn } from '@/entities/lot/OpensIn';
import type { UpcomingLot } from '@/entities/lot/upcoming';
import { formatMoney } from '@/shared/lib/money';
import { paths } from '@/shared/lib/paths';
import { revealLot } from '@/shared/lib/reveal';
import { SectionHeading } from './SectionHeading';
import './StartingSoon.css';
import { Thumbnail } from '@/entities/lot/Thumbnail';

type StartingSoonProps = { lots: UpcomingLot[]; serverOffsetMs: number };

export function StartingSoon({ lots, serverOffsetMs }: StartingSoonProps) {
  return (
    <section id="starting-soon" className="page-section" aria-labelledby="starting-soon-title">
      <SectionHeading id="starting-soon-title" title="Starting soon">
        The closest openings. Times are shown in your time zone.
      </SectionHeading>
      <ul className="soon">
        {lots.map((lot) => (
          <li
            key={lot.id}
            ref={revealLot}
            className="soon__row"
            style={{ '--hue': lot.hue } as CSSProperties}
          >
            <span className="soon__time">
              <OpensIn startsAt={lot.startsAt} serverOffsetMs={serverOffsetMs} />
            </span>
            <span className="soon__image" data-reveal-object="cutout">
              <Thumbnail src={lot.thumbnailSrc} deferred />
            </span>
            <div className="soon__name">
              <h3 className="type-display">
                <Link to={paths.lot(lot.id)}>{lot.title}</Link>
              </h3>
              <p>{lot.description}</p>
            </div>
            <p className="soon__terms type-figures">
              <b>From {formatMoney(lot.priceCents)}</b>
              <span>{lot.startsLabel}</span>
            </p>
          </li>
        ))}
      </ul>
    </section>
  );
}
