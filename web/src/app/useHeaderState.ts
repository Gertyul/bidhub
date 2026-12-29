import { useSyncExternalStore } from 'react';

type HeaderState = 'clear' | 'solid' | 'hidden';

const solidFrom = 40;
const hideAfterScreens = 0.6;
const directionThreshold = 4;

let state: HeaderState = 'clear';
let turnedAt = 0;

const readState = (y: number): HeaderState => {
  if (y <= solidFrom) return 'clear';
  if (y <= window.innerHeight * hideAfterScreens || y < turnedAt - directionThreshold) return 'solid';
  return y > turnedAt + directionThreshold ? 'hidden' : state === 'clear' ? 'solid' : state;
};

const subscribe = (onChange: () => void) => {
  const update = () => {
    const y = window.scrollY;
    const next = readState(y);
    if (Math.abs(y - turnedAt) > directionThreshold) turnedAt = y;
    if (next === state) return;
    state = next;
    onChange();
  };
  update();
  window.addEventListener('scroll', update, { passive: true });
  return () => window.removeEventListener('scroll', update);
};

export const useHeaderState = () => useSyncExternalStore(subscribe, () => state);
