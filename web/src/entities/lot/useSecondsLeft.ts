import { useCallback, useSyncExternalStore } from 'react';
import { secondsLeft } from '@/shared/lib/time';

export const useSecondsLeft = (endsAt: number, serverOffsetMs: number) => {
  const read = useCallback(() => secondsLeft(endsAt, Date.now() + serverOffsetMs), [endsAt, serverOffsetMs]);

  const subscribe = useCallback(
    (onChange: () => void) => {
      let timer: ReturnType<typeof setTimeout> | undefined;
      const schedule = () => {
        const remaining = endsAt - (Date.now() + serverOffsetMs);
        if (remaining <= 0) return;
        timer = setTimeout(
          () => {
            onChange();
            schedule();
          },
          remaining % 1000 || 1000,
        );
      };
      schedule();
      return () => clearTimeout(timer);
    },
    [endsAt, serverOffsetMs],
  );

  return useSyncExternalStore(subscribe, read);
};
