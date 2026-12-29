import { useState, type CSSProperties, type PointerEvent, type Ref } from 'react';
import { Link } from 'react-router';
import { cx } from '@/shared/lib/cx';
import { useSettled } from '@/shared/lib/useSettled';
import { formatMoney } from '@/shared/lib/money';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { Icon } from '@/shared/ui/Icon';
import { Skeleton } from '@/shared/ui/Skeleton';
import { Countdown } from './Countdown';
import type { LotStatus, LotSummary } from './lot';
import './LotCard.css';
import { PhotoFlight } from './PhotoFlight';
import { Price } from './Price';

export type LotCardSize = 'standard' | 'tall' | 'wide' | 'xl';

export type LotCardProps = {
  lot: LotSummary;
  size?: LotCardSize;
  saved?: boolean;
  reminded?: boolean;
  serverOffsetMs?: number;
  href?: string;
  photoLoading?: 'normal' | 'first' | 'deferred';
  ref?: Ref<HTMLElement>;
  className?: string | undefined;
  onOpen?: () => void;
  onSavedChange?: (saved: boolean) => void;
  onRemindedChange?: (reminded: boolean) => void;
};

function StatusBadge({ status }: { status: LotStatus }) {
  if (status.phase === 'upcoming') return null;
  if (status.phase === 'sold') return <Badge>{status.toYou ? 'Sold to you' : 'Sold'}</Badge>;
  if (status.standing === 'leading') return <Badge tone="signal">You lead</Badge>;
  if (status.standing === 'outbid') {
    return <Badge>{status.paddle !== undefined && <s aria-hidden="true">{status.paddle}</s>} Outbid</Badge>;
  }
  return <Badge tone="live">Live</Badge>;
}

const shortThousands = (cents: number) => `${(cents / 100_000).toLocaleString('en-US')}k`;

const estimateLabel = ({ low, high }: NonNullable<LotSummary['estimateCents']>) =>
  low % 100_000 === 0 && high % 100_000 === 0
    ? `Estimate $${shortThousands(low).slice(0, -1)}–${shortThousands(high)}`
    : `Estimate ${formatMoney(low)}–${formatMoney(high)}`;

const followPointer = (event: PointerEvent<HTMLElement>) => {
  if (event.pointerType !== 'mouse') return;
  const card = event.currentTarget;
  const box = card.getBoundingClientRect();
  card.style.setProperty('--glow-x', `${event.clientX - box.x}px`);
  card.style.setProperty('--glow-y', `${event.clientY - box.y}px`);
};

export function LotCard({
  lot,
  size = 'standard',
  saved = false,
  reminded = false,
  serverOffsetMs = 0,
  href,
  photoLoading = 'normal',
  ref,
  className,
  onOpen,
  onSavedChange,
  onRemindedChange,
}: LotCardProps) {
  const settled = useSettled();
  const [brokenSrc, setBrokenSrc] = useState<string>();
  const { status } = lot;
  const image = lot.image?.smallSrc === brokenSrc ? null : lot.image;
  const photoSrc = photoLoading === 'deferred' && !settled ? undefined : image?.smallSrc;

  return (
    <article
      ref={ref}
      className={cx('lot-card', `lot-card--${size}`, className)}
      data-image={image?.kind ?? 'none'}
      data-phase={status.phase}
      style={{ '--hue': lot.hue } as CSSProperties}
      onPointerMove={followPointer}
    >
      {image?.kind !== 'photo' && (
        <span aria-hidden="true" className="lot-card__number type-display">
          {lot.number}
        </span>
      )}
      {image?.kind === 'photo' && (
        <img src={photoSrc} alt="" aria-hidden="true" decoding="async" className="lot-card__backdrop" />
      )}
      {image && (
        <div className="lot-card__object" data-reveal-object={image.kind}>
          <PhotoFlight lotId={href && lot.id}>
            <img
              fetchPriority={photoLoading === 'first' ? 'high' : 'auto'}
              src={photoSrc}
              alt=""
              decoding="async"
              onError={() => setBrokenSrc(image.smallSrc)}
            />
          </PhotoFlight>
        </div>
      )}
      {image?.kind === 'photo' && (
        <Badge className="lot-card__lot type-figures">
          <span>Lot {lot.number}</span>
        </Badge>
      )}
      {!image && (
        <p className="lot-card__missing">
          <Icon name="image" className="size-7" />
          No photo
        </p>
      )}
      <div className="lot-card__top">
        <StatusBadge status={status} />
        {onSavedChange && (
          <button
            type="button"
            className="lot-card__save"
            aria-pressed={saved}
            aria-label={`Save lot ${lot.number}`}
            onClick={() => onSavedChange(!saved)}
          >
            <Icon name="bookmark" />
          </button>
        )}
      </div>
      <div className="lot-card__info">
        <h3 className="lot-card__title type-display">
          {href ? (
            <Link to={href}>{lot.title}</Link>
          ) : (
            <button type="button" onClick={onOpen}>
              {lot.title}
            </button>
          )}
        </h3>
        <div className="lot-card__line type-figures">
          <span className="lot-card__price">
            {status.phase === 'upcoming' && <span className="lot-card__from">From </span>}
            <Price cents={lot.priceCents} />
          </span>
          {status.phase === 'live' && <Countdown endsAt={status.endsAt} serverOffsetMs={serverOffsetMs} />}
          {status.phase === 'upcoming' && <span>{status.startsLabel}</span>}
          {status.phase === 'sold' && <span>{lot.bidCount ?? 0} bids</span>}
        </div>
        <p className="lot-card__description">{lot.description}</p>
        <div className="lot-card__more type-figures">
          {status.phase === 'sold' ? (
            <span>{status.soldLabel}</span>
          ) : (
            lot.estimateCents && <span>{estimateLabel(lot.estimateCents)}</span>
          )}
          {status.phase === 'live' && (
            <Button
              variant="bid"
              size="small"
              aria-label={`Enter the saleroom for ${lot.title}`}
              onClick={onOpen}
            >
              Enter
            </Button>
          )}
          {status.phase === 'upcoming' && onRemindedChange && (
            <Button size="small" aria-pressed={reminded} onClick={() => onRemindedChange(!reminded)}>
              {reminded ? 'Reminder set' : 'Remind me'}
            </Button>
          )}
        </div>
      </div>
    </article>
  );
}

export function LotCardSkeleton({ size = 'standard' }: { size?: LotCardSize }) {
  return (
    <div role="status" className={cx('lot-card-skeleton', `lot-card--${size}`)}>
      <span className="sr-only">Loading lot</span>
      <Skeleton className="absolute inset-x-[18%] top-[14%] bottom-[38%]" />
      <div className="lot-card-skeleton__info">
        <Skeleton className="h-6 w-3/4" />
        <Skeleton className="h-4 w-1/2" />
      </div>
    </div>
  );
}
