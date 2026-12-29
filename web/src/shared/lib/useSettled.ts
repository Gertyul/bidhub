import { useSyncExternalStore } from 'react';

const gestures = ['scroll', 'wheel', 'pointerdown', 'keydown'];
const firstPaintMs = 250;
const listeners = new Set<() => void>();
let settled = false;
let started = false;

const settle = () => {
  if (settled) return;
  settled = true;
  gestures.forEach((name) => window.removeEventListener(name, settle));
  listeners.forEach((notify) => notify());
};

const settleAfterPaint = () => setTimeout(settle, firstPaintMs);

const start = () => {
  started = true;
  gestures.forEach((name) => window.addEventListener(name, settle, { passive: true }));
  if (document.readyState === 'complete') settleAfterPaint();
  else window.addEventListener('load', settleAfterPaint, { once: true });
};

const subscribe = (notify: () => void) => {
  if (!started) start();
  listeners.add(notify);
  return () => listeners.delete(notify);
};

export const useSettled = () => useSyncExternalStore(subscribe, () => settled);
