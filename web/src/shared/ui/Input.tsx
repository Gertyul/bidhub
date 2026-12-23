import { useId, type ComponentProps, type ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';

export type InputProps = Omit<ComponentProps<'input'>, 'id'> & {
  label: string;
  hideLabel?: boolean;
  hint?: string;
  error?: string | undefined;
  icon?: ReactNode;
};

export function Input({
  label,
  hideLabel = false,
  hint,
  error,
  icon,
  disabled,
  className,
  ...rest
}: InputProps) {
  const id = useId();
  const messageId = `${id}-message`;
  const message = error ?? hint;

  return (
    <div className={cx('grid gap-2', className)}>
      <label htmlFor={id} className={hideLabel ? 'sr-only' : 'text-label text-soft'}>
        {label}
      </label>
      <div
        className={cx(
          'flex h-14 items-center gap-3 rounded-control bg-control px-4 inset-ring transition-shadow duration-200',
          'focus-within:inset-ring-2 focus-within:inset-ring-ink',
          error ? 'inset-ring-2 inset-ring-ink' : 'inset-ring-edge',
          disabled && 'opacity-45',
        )}
      >
        {icon}
        <input
          {...rest}
          id={id}
          disabled={disabled}
          aria-invalid={error ? true : undefined}
          aria-describedby={message ? messageId : undefined}
          className="h-full flex-1 bg-transparent text-body outline-none placeholder:text-placeholder"
        />
      </div>
      <p
        id={messageId}
        role="status"
        className={cx(
          'empty:-mt-2',
          error
            ? 'w-fit rounded-card bg-ink px-3.25 py-2.25 text-label leading-[1.3] font-semibold text-inverse'
            : 'text-label text-soft',
        )}
      >
        {message}
      </p>
    </div>
  );
}
