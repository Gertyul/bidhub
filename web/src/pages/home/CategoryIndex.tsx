import type { CSSProperties } from 'react';
import { Link } from 'react-router';
import { categories, categoryKeys } from '@/entities/lot/categories';
import type { UpcomingLot } from '@/entities/lot/upcoming';
import { paths } from '@/shared/lib/paths';
import { revealLot } from '@/shared/lib/reveal';
import { useSettled } from '@/shared/lib/useSettled';
import { CountBadge } from '@/shared/ui/CountBadge';
import './CategoryIndex.css';
import type { LotList } from '@/entities/lot/queries';
import { SectionHeading } from './SectionHeading';

type CategoryIndexProps = { counts: LotList['categories']; lots: UpcomingLot[] };

export function CategoryIndex({ counts, lots }: CategoryIndexProps) {
  const settled = useSettled();
  const shown = categoryKeys
    .map((key) => ({
      key,
      ...categories[key],
      count: counts.find((category) => category.key === key)?.count ?? 0,
      picture: lots.findLast((lot) => lot.category === key && lot.image?.kind === 'cutout')?.thumbnailSrc,
    }))
    .filter(({ count }) => count > 0);

  return (
    <section className="page-section" aria-labelledby="categories-title">
      <SectionHeading id="categories-title" title="Categories" />
      <ul className="category-index">
        {shown.map(({ key, name, hue, count, picture }) => (
          <li key={key} ref={revealLot} style={{ '--hue': hue } as CSSProperties}>
            <Link to={paths.category(key)} className="group">
              <span className="category-index__name type-display">{name}</span>
              <CountBadge count={count} label={count === 1 ? 'lot' : 'lots'} />
              {picture && (
                <img
                  src={settled ? picture : undefined}
                  alt=""
                  decoding="async"
                  data-reveal-object="cutout"
                />
              )}
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
