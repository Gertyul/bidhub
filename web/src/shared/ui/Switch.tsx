import { Switch as Primitive } from 'radix-ui';
import { useId, type ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';

export type SwitchProps = {
  children: ReactNode;
  detail?: string;
  checked?: boolean;
  defaultChecked?: boolean;
  disabled?: boolean;
  onCheckedChange?: (checked: boolean) => void;
  className?: string;
};

export function Switch({ children, detail, className, disabled = false, ...root }: SwitchProps) {
  const id = useId();

  return (
    <div
      className={cx(
        'relative inline-flex min-h-15 items-center gap-3 rounded-control bg-control px-4.5 text-label leading-tight inset-ring inset-ring-edge transition-colors duration-200',
        disabled ? 'text-mute' : 'hover:bg-control-hover',
        className,
      )}
    >
      <span className="flex-1">
        <label htmlFor={id} className={cx('before:absolute before:inset-0', !disabled && 'cursor-pointer')}>
          {children}
        </label>
        {detail && (
          <small id={`${id}-detail`} className={cx('block text-small', !disabled && 'text-soft')}>
            {detail}
          </small>
        )}
      </span>
      <Primitive.Root
        {...root}
        id={id}
        disabled={disabled}
        aria-describedby={detail ? `${id}-detail` : undefined}
        className="relative h-5 w-8.5 flex-none rounded-pill bg-[#ffffff33] transition-colors duration-250 data-[state=checked]:bg-ink data-[disabled]:opacity-45"
      >
        <Primitive.Thumb className="absolute top-0.75 left-0.75 size-3.5 rounded-pill bg-ink transition-transform duration-250 ease-stage data-[state=checked]:translate-x-3.5 data-[state=checked]:bg-inverse" />
      </Primitive.Root>
    </div>
  );
}
