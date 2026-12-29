import { cx } from '@/shared/lib/cx';
import { describeWait, splitWait } from '@/shared/lib/time';
import { ClockDigits } from './ClockDigits';
import './Countdown.css';
import { useSecondsLeft } from './useSecondsLeft';

export type OpensInProps = {
  startsAt: number;
  serverOffsetMs?: number;
  className?: string;
};

export function OpensIn({ startsAt, serverOffsetMs = 0, className }: OpensInProps) {
  const seconds = useSecondsLeft(startsAt, serverOffsetMs);

  return (
    <span role="timer" className={cx('opens-in type-display type-figures', className)}>
      <span className="sr-only">{seconds === 0 ? 'Opening now' : `Opens in ${describeWait(seconds)}`}</span>
      <span aria-hidden="true" className="countdown__digits">
        {seconds === 0
          ? 'Now'
          : splitWait(seconds).map(({ value, unit }) => (
              <span key={unit} className="opens-in__part">
                <ClockDigits clock={value} />
                <span className="opens-in__unit">{unit}</span>
              </span>
            ))}
      </span>
    </span>
  );
}
