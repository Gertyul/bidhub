import { useEffect, useState } from 'react';
import { cx } from '@/shared/lib/cx';
import { describeDuration, formatClock } from '@/shared/lib/time';
import './Countdown.css';
import { useSecondsLeft } from './useSecondsLeft';

export const finalSeconds = 30;
const urgentSeconds = 120;
const extensionShownMs = 4500;

export type CountdownProps = {
  endsAt: number;
  serverOffsetMs?: number;
  size?: 'room' | 'hero' | 'inline';
  className?: string;
};

const useExtension = (endsAt: number) => {
  const [previousEnd, setPreviousEnd] = useState(endsAt);
  const [extension, setExtension] = useState<string>();

  if (previousEnd !== endsAt) {
    const added = Math.round((endsAt - previousEnd) / 1000);
    setPreviousEnd(endsAt);
    setExtension(added > 0 ? `Extended by ${describeDuration(added)}` : undefined);
  }

  useEffect(() => {
    if (!extension) return;
    const timer = setTimeout(() => setExtension(undefined), extensionShownMs);
    return () => clearTimeout(timer);
  }, [extension, endsAt]);

  return extension;
};

const stageLabel = (seconds: number) => {
  if (seconds === 0) return 'Hammer down';
  return seconds <= finalSeconds ? 'Last 30 seconds' : 'Time left';
};

export function Countdown({ endsAt, serverOffsetMs = 0, size = 'inline', className }: CountdownProps) {
  const seconds = useSecondsLeft(endsAt, serverOffsetMs);
  const extension = useExtension(endsAt);
  const clock = formatClock(seconds);
  const spoken = seconds === 0 ? 'Bidding closed' : `${describeDuration(seconds)} left`;
  const final = seconds > 0 && seconds <= finalSeconds;

  if (size === 'inline') {
    return (
      <span role="timer" className={cx('type-figures', seconds <= urgentSeconds && 'text-signal', className)}>
        <span className="sr-only">{spoken}</span>
        <span aria-hidden="true">{seconds === 0 ? 'Sold' : `${clock} left`}</span>
      </span>
    );
  }

  return (
    <div className={cx('countdown', `countdown--${size}`, className)} data-final={final || undefined}>
      {size === 'room' && (
        <p aria-hidden="true" className="countdown__label">
          <span>{stageLabel(seconds)}</span>
          {extension && <span className="countdown__extension">{extension}</span>}
        </p>
      )}
      <div role="timer">
        <span className="sr-only">{spoken}</span>
        <span aria-hidden="true" className="countdown__digits type-display">
          {Array.from(clock).map((character, index) => (
            <span
              key={`${clock.length}-${index}-${character}`}
              data-digit={character === ':' ? undefined : true}
              className="countdown__character"
            >
              {character}
            </span>
          ))}
        </span>
      </div>
      {size === 'room' && (
        <>
          <div aria-hidden="true" className="countdown__fuse">
            <span
              style={{
                transform: `scaleX(${Math.min(1, seconds / finalSeconds)})`,
                transition: 'transform 1s linear',
              }}
            />
          </div>
          <p role="status" className="sr-only">
            {extension ?? (final ? 'Last 30 seconds' : '')}
          </p>
        </>
      )}
    </div>
  );
}
