import { useEffect, useRef } from 'react';
import { useReducedMotion } from '@/shared/lib/useReducedMotion';
import type { LotImage } from '../lot';
import type { StageBid } from '../LotStage';
import type { StageLight } from './lights';
import type { StageLayout } from './placement';
import { StageRenderer } from './StageRenderer';

const ownBidFlash = 0.9;
const rivalBidFlash = 0.45;

export type StageCanvasProps = {
  lotNumber: number;
  light: StageLight;
  layout: StageLayout;
  image: LotImage;
  lastBid: StageBid | undefined;
  photoFirst: boolean;
  onDrawn: () => void;
  onUnavailable: () => void;
};

export default function StageCanvas({
  image,
  lotNumber,
  light,
  layout,
  lastBid,
  photoFirst,
  onDrawn,
  onUnavailable,
}: StageCanvasProps) {
  const host = useRef<HTMLDivElement>(null);
  const renderer = useRef<StageRenderer>(undefined);
  const still = useReducedMotion();
  const shownBid = useRef(lastBid?.id);

  useEffect(() => {
    if (!host.current) return;
    const canvas = document.createElement('canvas');
    canvas.setAttribute('role', 'img');
    host.current.append(canvas);
    const stage = StageRenderer.create(canvas, {
      layout,
      still,
      quietStart: photoFirst,
      onDrawn,
      onError: onUnavailable,
    });
    renderer.current = stage;
    if (!stage) onUnavailable();
    return () => {
      renderer.current = undefined;
      stage?.dispose();
      canvas.remove();
    };
  }, [layout, still, photoFirst, onDrawn, onUnavailable]);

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
