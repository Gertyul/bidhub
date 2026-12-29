import { useEffect, useState } from 'react';
import type { ScenePhase } from '@/entities/lot/LotScene';
import type { UpcomingLot } from '@/entities/lot/upcoming';
import { useReducedMotion } from '@/shared/lib/useReducedMotion';

const darknessMs = 360;
const longestWaitMs = 2500;

const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

const loadImage = async (src: string) => {
  const image = new Image();
  image.crossOrigin = 'anonymous';
  image.src = src;
  await image.decode();
};

export const preloadLot = ({ image }: UpcomingLot) =>
  Promise.allSettled([
    image && loadImage(image.src),
    image?.kind === 'cutout' && image.normalSrc && loadImage(image.normalSrc),
  ]);

export const useLotChange = (lots: UpcomingLot[]) => {
  const reducedMotion = useReducedMotion();
  const [choice, setChoice] = useState<string>();
  const [shownId, setShownId] = useState<string>();
  const chosen = lots.find(({ id }) => id === choice) ?? lots[0];
  const shown = lots.find(({ id }) => id === shownId) ?? lots[0];
  const lot = reducedMotion ? chosen : shown;
  const leaving = lot?.id !== chosen?.id;

  useEffect(() => {
    if (!leaving || !chosen) return;
    let cancelled = false;
    const ready = Promise.race([preloadLot(chosen), wait(longestWaitMs)]);
    void Promise.all([ready, wait(darknessMs)]).then(() => {
      if (!cancelled) setShownId(chosen.id);
    });
    return () => {
      cancelled = true;
    };
  }, [leaving, chosen]);

  const phase: ScenePhase = leaving ? 'leaving' : shownId === undefined ? 'opening' : 'entering';

  return { lot, chosenId: chosen?.id ?? '', phase, choose: setChoice } as const;
};
