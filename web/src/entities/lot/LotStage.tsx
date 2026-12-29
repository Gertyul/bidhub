import { lazy, Suspense, useEffect, useState, type ComponentType, type ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import { useIdle } from '@/shared/lib/useIdle';
import { Icon } from '@/shared/ui/Icon';
import type { LotImage } from './lot';
import './LotStage.css';
import { compactStage } from './photoSources';
import { PhotoFlight } from './PhotoFlight';
import type { StageLight } from './stage/lights';
import type { StageCanvasProps } from './stage/StageCanvas';
import type { StageLayout } from './stage/placement';

const fadeMs = 700;

export type StageBid = { id: string | number; own: boolean };

export type LotStageProps = {
  image: LotImage | null;
  lotNumber: number;
  light?: StageLight;
  layout?: StageLayout;
  lastBid?: StageBid;
  photoFirst?: boolean;
  preview?: boolean;
  lotId?: string | undefined;
  children?: ReactNode;
  className?: string;
};

function MissingCanvas({ onUnavailable }: { onUnavailable: () => void }) {
  useEffect(onUnavailable, [onUnavailable]);
  return null;
}

const StageCanvas = lazy<ComponentType<StageCanvasProps>>(() =>
  import('./stage/StageCanvas').catch(() => ({ default: MissingCanvas })),
);

const FlatNumber = lazy<ComponentType<{ lotNumber: number; ratio: number }>>(() =>
  import('./stage/FlatNumber').catch(() => ({ default: () => null })),
);

export function LotStage({
  image,
  lotNumber,
  light = 'idle',
  layout = 'room',
  lastBid,
  photoFirst = false,
  preview = false,
  lotId,
  children,
  className,
}: LotStageProps) {
  const idle = useIdle();
  const [drawn, setDrawn] = useState(false);
  const [covered, setCovered] = useState(false);
  const [showDrawn] = useState(() => () => setDrawn(true));
  const [unavailable, setUnavailable] = useState(false);
  const [brokenSrc, setBrokenSrc] = useState<string>();
  const [showUnavailable] = useState(() => () => setUnavailable(true));
  const shown = image && image.smallSrc !== brokenSrc ? image : null;
  const flat = unavailable || !shown;
  const showsPhoto = shown && (unavailable || (photoFirst && !covered));
  const showsCanvas = shown && !unavailable && (!photoFirst || idle);

  useEffect(() => {
    if (!drawn) return;
    const timer = setTimeout(() => setCovered(true), fadeMs);
    return () => clearTimeout(timer);
  }, [drawn]);

  return (
    <div
      className={cx('lot-stage', className)}
      data-layout={layout}
      data-light={light}
      data-flat={flat || (photoFirst && !covered) || undefined}
      data-drawn={drawn || undefined}
    >
      {shown && unavailable && layout === 'hero' && (
        <Suspense>
          <FlatNumber lotNumber={lotNumber} ratio={shown.ratio ?? 1} />
        </Suspense>
      )}
      {showsPhoto && (
        <div className="lot-stage__flat">
          <picture className="contents">
            {photoFirst && <source media={compactStage} srcSet={shown.smallSrc} />}
            <PhotoFlight lotId={lotId}>
              <img
                src={photoFirst ? shown.src : shown.smallSrc}
                alt={showsCanvas ? '' : shown.alt}
                crossOrigin="anonymous"
                style={preview ? { backgroundImage: `url("${shown.smallSrc}")` } : undefined}
                fetchPriority={photoFirst ? 'high' : 'auto'}
                onError={() => setBrokenSrc(shown.smallSrc)}
              />
            </PhotoFlight>
          </picture>
        </div>
      )}
      {showsCanvas && (
        <Suspense>
          <StageCanvas
            image={shown}
            lotNumber={lotNumber}
            light={light}
            layout={layout}
            lastBid={lastBid}
            photoFirst={photoFirst}
            onDrawn={showDrawn}
            onUnavailable={showUnavailable}
          />
        </Suspense>
      )}
      {!shown && (
        <p className="lot-stage__missing">
          <Icon name="image" className="size-9" />
          No photo
        </p>
      )}
      {children}
    </div>
  );
}
