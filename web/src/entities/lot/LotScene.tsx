import type { ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import { Skeleton } from '@/shared/ui/Skeleton';
import type { LotImage } from './lot';
import { LotStage } from './LotStage';
import './LotScene.css';
import { OpensIn } from './OpensIn';
import { Price } from './Price';

export type ScenePhase = 'opening' | 'leaving' | 'entering';

type SceneLot = {
  number: number;
  title: string;
  description: string;
  priceCents: number;
  startsAt: number;
};

export type LotSceneProps = {
  lot: SceneLot;
  image: LotImage | null;
  label: string;
  trail: ReactNode;
  serverOffsetMs: number;
  phase?: ScenePhase;
  opened?: boolean;
  preview?: boolean;
  flightId?: string;
  action?: ReactNode;
  children?: ReactNode;
  className?: string;
};

export function LotScene({
  lot,
  image,
  label,
  trail,
  serverOffsetMs,
  phase = 'opening',
  opened = false,
  preview = false,
  flightId,
  action,
  children,
  className,
}: LotSceneProps) {
  return (
    <section className={cx('hero', className)} aria-label={label}>
      <LotStage
        image={image}
        lotNumber={lot.number}
        layout="hero"
        light={phase === 'leaving' ? 'off' : 'idle'}
        photoFirst
        preview={preview}
        lotId={flightId}
        className="hero__stage"
      />
      <div className="hero__copy" data-phase={phase}>
        <div className="hero__lot hero__trail type-figures">{trail}</div>
        <h1 className="hero__title type-display">{lot.title}</h1>
        <p className="text-soft">{lot.description}</p>
        <dl className="hero__terms">
          <div>
            <dt>Starting price</dt>
            <dd>
              <Price cents={lot.priceCents} size="hero" />
            </dd>
          </div>
          <div>
            <dt>{opened ? 'Bidding' : 'Opens in'}</dt>
            <dd>
              {opened ? 'Not open yet' : <OpensIn startsAt={lot.startsAt} serverOffsetMs={serverOffsetMs} />}
            </dd>
          </div>
        </dl>
        {action}
      </div>
      {children}
    </section>
  );
}

export function SceneSkeleton({ label }: { label: string }) {
  return (
    <section className="hero hero--empty hero--loading" role="status">
      <span className="sr-only">{label}</span>
      <div className="hero__copy">
        <Skeleton className="h-5 w-40" />
        <Skeleton className="mt-4 h-14 w-full" />
        <Skeleton className="mt-4 h-5 w-3/5" />
        <Skeleton className="mt-7 h-24 w-4/5" />
        <Skeleton className="mt-5 h-14 w-40" />
      </div>
    </section>
  );
}

type SceneNoticeProps = { title: string; text: string; action?: ReactNode; announced?: boolean };

export function SceneNotice({ title, text, action, announced = false }: SceneNoticeProps) {
  return (
    <section className="hero hero--empty">
      <div className="hero__copy" role={announced ? 'alert' : undefined}>
        <h1 className="hero__title type-display">{title}</h1>
        <p className="max-w-[44ch] text-lead text-soft">{text}</p>
        {action && <div className="mt-7">{action}</div>}
      </div>
    </section>
  );
}
