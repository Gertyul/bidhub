import { Checkbox as Primitive } from 'radix-ui';
import { useId, type ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import { Icon } from './Icon';

export type CheckboxProps = {
  children: ReactNode;
  checked?: boolean | 'indeterminate';
  defaultChecked?: boolean | 'indeterminate';
  disabled?: boolean;
  required?: boolean;
  name?: string;
  onCheckedChange?: (checked: boolean | 'indeterminate') => void;
  className?: string;
};

export function Checkbox({ children, className, disabled = false, ...root }: CheckboxProps) {
  const id = useId();

  return (
    <div className={cx('flex min-h-11 items-center gap-3', disabled && 'opacity-45', className)}>
      <Primitive.Root
        {...root}
        id={id}
        disabled={disabled}
        className="group relative grid size-6 flex-none place-items-center rounded-control bg-control inset-ring inset-ring-edge-strong transition-colors duration-200 before:absolute before:-inset-2.5 hover:bg-control-hover data-[state=checked]:bg-ink data-[state=checked]:text-inverse data-[state=indeterminate]:bg-ink data-[state=indeterminate]:text-inverse"
      >
        <Primitive.Indicator>
          <Icon name="check" className="size-4.5 stroke-2 group-data-[state=indeterminate]:hidden" />
          <span className="hidden h-0.5 w-3 bg-current group-data-[state=indeterminate]:block" />
        </Primitive.Indicator>
      </Primitive.Root>
      <label htmlFor={id} className={cx('text-body', !disabled && 'cursor-pointer')}>
        {children}
      </label>
    </div>
  );
}
