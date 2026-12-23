import { useEffect, useRef, useState, type ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import { useReducedMotion } from '@/shared/lib/useReducedMotion';
import { Icon } from '@/shared/ui/Icon';
import type { LotImage } from './lot';
import './LotStage.css';
import type { StageLight } from './stage/lights';
import type { StageLayout } from './stage/placement';
import { StageRenderer } from './stage/StageRenderer';

const ownBidFlash = 0.9;
const rivalBidFlash = 0.45;

export type StageBid = { id: string | number; own: boolean };

export type LotStageProps = {
  image: LotImage | null;
  lotNumber: number;
  light?: StageLight;
  layout?: StageLayout;
  lastBid?: StageBid;
  children?: ReactNode;
  className?: string;
};

type StageCanvasProps = Required<Pick<LotStageProps, 'lotNumber' | 'light' | 'layout'>> & {
  image: LotImage;
  lastBid: StageBid | undefined;
  onUnavailable: () => void;
};

function StageCanvas({ image, lotNumber, light, layout, lastBid, onUnavailable }: StageCanvasProps) {
  const host = useRef<HTMLDivElement>(null);
  const renderer = useRef<StageRenderer>(undefined);
  const still = useReducedMotion();
  const shownBid = useRef(lastBid?.id);

  useEffect(() => {
    if (!host.current) return;
    const canvas = document.createElement('canvas');
    canvas.setAttribute('role', 'img');
    host.current.append(canvas);
    const stage = StageRenderer.create(canvas, { layout, still, onError: onUnavailable });
    renderer.current = stage;
    if (!stage) onUnavailable();
    return () => {
      renderer.current = undefined;
      stage?.dispose();
      canvas.remove();
    };
  }, [layout, still, onUnavailable]);

  useEffect(() => {
    host.current?.querySelector('canvas')?.setAttribute('aria-label', image.alt);
    void renderer.current?.show(image, String(lotNumber));
  }, [image, lotNumber, layout, still]);

  useEffect(() => {
    renderer.current?.setLight(light);
  }, [light, layout, still]);

  useEffect(() => {
    if (!lastBid || lastBid.id === shownBid.current) return;
    shownBid.current = lastBid.id;
    renderer.current?.pulse(lastBid.own ? ownBidFlash : rivalBidFlash);
  }, [lastBid]);

  return <div ref={host} className="lot-stage__canvas" />;
}

export function LotStage({
  image,
  lotNumber,
  light = 'idle',
  layout = 'room',
  lastBid,
  children,
  className,
}: LotStageProps) {
  const [unavailable, setUnavailable] = useState(false);
  const [brokenSrc, setBrokenSrc] = useState<string>();
  const [showUnavailable] = useState(() => () => setUnavailable(true));
  const shown = image && image.smallSrc !== brokenSrc ? image : null;
  const flat = unavailable || !shown;

  return (
    <div
      className={cx('lot-stage', className)}
      data-layout={layout}
      data-light={light}
      data-flat={flat || undefined}
    >
      {shown && !unavailable && (
        <StageCanvas
          image={shown}
          lotNumber={lotNumber}
          light={light}
          layout={layout}
          lastBid={lastBid}
          onUnavailable={showUnavailable}
        />
      )}
      {shown && unavailable && (
        <div className="lot-stage__flat">
          <img src={shown.smallSrc} alt={shown.alt} onError={() => setBrokenSrc(shown.smallSrc)} />
        </div>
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
