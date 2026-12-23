import { useId, type KeyboardEvent, type Ref } from 'react';
import { cx } from '@/shared/lib/cx';
import { formatDollarAmount, formatMoney } from '@/shared/lib/money';
import {
  moveBid,
  parseDollars,
  quickMultipliers,
  resolveBid,
  type BidDraft,
  type BidLimits,
} from './bidDraft';
import './BidStepper.css';

export type BidStepperProps = {
  variant?: 'field' | 'quick';
  draft: BidDraft;
  limits: BidLimits;
  onDraftChange: (draft: BidDraft) => void;
  onSubmit?: () => void;
  closed?: boolean;
  label?: string;
  inputRef?: Ref<HTMLInputElement>;
  className?: string;
};

type AmountInputProps = {
  label: string;
  value: string;
  error: string | undefined;
  closed: boolean;
  placeholder?: string;
  inputRef: Ref<HTMLInputElement> | undefined;
  onType: (text: string) => void;
  onLeave: (text: string) => void;
  onSubmit: (() => void) | undefined;
};

function AmountInput({
  label,
  value,
  error,
  closed,
  placeholder,
  inputRef,
  onType,
  onLeave,
  onSubmit,
}: AmountInputProps) {
  const hintId = useId();
  const submitOnEnter = (event: KeyboardEvent) => {
    if (event.key === 'Enter') {
      event.preventDefault();
      onSubmit?.();
    }
  };

  return (
    <>
      <label>
        <span aria-hidden="true">$</span>
        <input
          ref={inputRef}
          className="type-figures"
          inputMode="numeric"
          autoComplete="off"
          enterKeyHint="done"
          maxLength={11}
          aria-label={label}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? hintId : undefined}
          placeholder={placeholder}
          readOnly={closed}
          aria-disabled={closed || undefined}
          value={value}
          onChange={(event) => onType(event.target.value)}
          onFocus={(event) => event.target.select()}
          onBlur={(event) => onLeave(event.target.value)}
          onKeyDown={submitOnEnter}
        />
      </label>
      <p id={hintId} role="status" className="bid-hint">
        {error}
      </p>
    </>
  );
}

const tidy = (text: string) => {
  const cents = parseDollars(text);
  return cents === undefined ? text : formatDollarAmount(cents);
};

export function BidStepper({
  variant = 'field',
  draft,
  limits,
  onDraftChange,
  onSubmit,
  closed = false,
  label,
  inputRef,
  className,
}: BidStepperProps) {
  const amount = resolveBid(draft, limits);
  const typed = draft.source === 'typed';
  const error = typed && !closed ? amount.error : undefined;
  const submit = closed ? undefined : onSubmit;
  const input = { error, closed, inputRef, onSubmit: submit };
  const type = (text: string) => onDraftChange({ source: 'typed', text });

  if (variant === 'quick') {
    return (
      <div
        role="group"
        aria-label={label ?? 'Raise by'}
        data-closed={closed || undefined}
        className={cx('bid-quick type-figures', className)}
      >
        {quickMultipliers.map((multiplier) => (
          <button
            key={multiplier}
            type="button"
            aria-pressed={draft.source === 'quick' && draft.multiplier === multiplier}
            aria-disabled={closed || undefined}
            onClick={() => !closed && onDraftChange({ source: 'quick', multiplier })}
          >
            +{formatMoney(limits.stepCents * multiplier)}
          </button>
        ))}
        <div className="bid-quick__own" data-filled={typed || undefined}>
          <AmountInput
            {...input}
            label="Your own amount"
            placeholder="Other"
            value={typed ? draft.text : ''}
            onType={(text) =>
              text.trim() === '' ? onDraftChange({ source: 'quick', multiplier: 1 }) : type(text)
            }
            onLeave={(text) => typed && type(tidy(text))}
          />
        </div>
      </div>
    );
  }

  const cents = amount.cents ?? limits.minimumCents;
  const atMinimum = closed || cents <= limits.minimumCents;
  const atMaximum = closed || cents >= limits.availableCents;
  const move = (direction: 1 | -1) => onDraftChange(moveBid(draft, direction, limits));

  return (
    <div data-closed={closed || undefined} className={cx('bid-field', className)}>
      <button
        type="button"
        aria-label="One step lower"
        aria-disabled={atMinimum || undefined}
        onClick={() => !atMinimum && move(-1)}
      >
        −
      </button>
      <AmountInput
        {...input}
        label={label ?? 'Your bid in dollars'}
        value={typed ? draft.text : formatDollarAmount(cents)}
        onType={type}
        onLeave={(text) => {
          if (!typed) return;
          if (text.trim() === '') onDraftChange({ source: 'steps', cents: limits.minimumCents });
          else type(tidy(text));
        }}
      />
      <button
        type="button"
        aria-label="One step higher"
        aria-disabled={atMaximum || undefined}
        onClick={() => !atMaximum && move(1)}
      >
        +
      </button>
    </div>
  );
}
