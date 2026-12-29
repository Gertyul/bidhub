import { useEffect, useState } from 'react';

const settleMs = 200;
const longestWaitMs = 2000;

const whenIdle = (run: () => void) => {
  if (typeof window.requestIdleCallback === 'function') {
    const id = window.requestIdleCallback(run, { timeout: longestWaitMs });
    return () => window.cancelIdleCallback(id);
  }
  const timer = setTimeout(run, settleMs);
  return () => clearTimeout(timer);
};

export const useIdle = () => {
  const [idle, setIdle] = useState(false);

  useEffect(() => {
    let cancel: (() => void) | undefined;
    const start = () => {
      cancel = whenIdle(() => setIdle(true));
    };
    if (document.readyState === 'complete') start();
    else window.addEventListener('load', start, { once: true });
    return () => {
      window.removeEventListener('load', start);
      cancel?.();
    };
  }, []);

  return idle;
};
