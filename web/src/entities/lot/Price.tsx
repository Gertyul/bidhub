import { useEffect, useRef, useState } from 'react';
import { cx } from '@/shared/lib/cx';
import { formatMoney } from '@/shared/lib/money';
import { useReducedMotion } from '@/shared/lib/useReducedMotion';
import './Price.css';

const faces = '0123456789';
const digitDelay = 0.045;

export type PriceProps = {
  cents: number;
  size?: 'room' | 'hero' | 'inline';
  className?: string;
};

function InlinePrice({ cents, className }: { cents: number; className: string | undefined }) {
  const element = useRef<HTMLSpanElement>(null);
  const shown = useRef(cents);
  const reducedMotion = useReducedMotion();

  useEffect(() => {
    if (shown.current === cents) return;
    shown.current = cents;
    if (reducedMotion || !element.current) return;
    const color = getComputedStyle(element.current).color;
    const signal = getComputedStyle(element.current).getPropertyValue('--color-signal').trim();
    const flash = element.current.animate([{ color: signal }, { color }], {
      duration: 1200,
      easing: 'ease-out',
    });
    return () => flash.cancel();
  }, [cents, reducedMotion]);

  return (
    <span ref={element} className={cx('type-figures', className)}>
      {formatMoney(cents)}
    </span>
  );
}

function DrumPrice({
  cents,
  size,
  className,
}: Required<Pick<PriceProps, 'cents' | 'size'>> & { className: string | undefined }) {
  const text = formatMoney(cents);
  const [history, setHistory] = useState({ current: text, previous: text });
  if (history.current !== text) setHistory({ current: text, previous: history.current });
  const changes = Array.from(text).map(
    (character, index) => faces.includes(character) && character !== history.previous[index],
  );

  return (
    <span className={cx('price type-display', `price--${size}`, className)}>
      <span className="sr-only">{text}</span>
      <span aria-hidden="true" className="price__digits">
        {Array.from(text).map((character, index) => {
          const key = `${text.length}-${index}`;
          if (!faces.includes(character)) {
            return (
              <span key={key} className="price__mark">
                {character}
              </span>
            );
          }
          return (
            <span key={key} className="price__digit">
              <span
                className="price__drum"
                style={{
                  transform: `translateY(${-Number(character) * 10}%)`,
                  transitionDelay: `${changes.slice(0, index).filter(Boolean).length * digitDelay}s`,
                }}
              >
                {Array.from(faces).map((face) => (
                  <span key={face} className="price__face">
                    {face}
                  </span>
                ))}
              </span>
            </span>
          );
        })}
      </span>
    </span>
  );
}

export function Price({ cents, size = 'inline', className }: PriceProps) {
  return size === 'inline' ? (
    <InlinePrice cents={cents} className={className} />
  ) : (
    <DrumPrice cents={cents} size={size} className={className} />
  );
}
