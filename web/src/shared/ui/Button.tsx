import type { ComponentProps, MouseEvent } from 'react';
import { cx } from '@/shared/lib/cx';
import './Button.css';

const sizes = {
  large: 'min-h-15 px-6.5 text-[19px]',
  medium: 'min-h-14 px-6.5 text-action',
  small: 'min-h-11 px-4 text-label',
};

export type ButtonProps = Omit<ComponentProps<'button'>, 'disabled'> & {
  variant?: 'bid' | 'outline' | 'light';
  size?: keyof typeof sizes;
  sending?: boolean;
  disabled?: boolean;
};

export function Button({
  variant = 'outline',
  size = 'medium',
  sending = false,
  disabled = false,
  type = 'button',
  className,
  onClick,
  ...rest
}: ButtonProps) {
  const inactive = disabled || sending;
  const handleClick = (event: MouseEvent<HTMLButtonElement>) => {
    if (inactive) {
      event.preventDefault();
      event.stopPropagation();
      return;
    }
    onClick?.(event);
  };

  return (
    <button
      {...rest}
      type={type}
      aria-disabled={inactive || undefined}
      aria-busy={sending || undefined}
      className={cx('button', `button--${variant}`, sizes[size], className)}
      onClick={handleClick}
    />
  );
}
