import { useId } from 'react';
import { cx } from '@/shared/lib/cx';
import { Icon } from './Icon';

export type NativeSelectProps = {
  label: string;
  hideLabel?: boolean;
  options: { value: string; label: string }[];
  value: string;
  onValueChange: (value: string) => void;
  className?: string;
};

export function NativeSelect({
  label,
  hideLabel = false,
  options,
  value,
  onValueChange,
  className,
}: NativeSelectProps) {
  const id = useId();

  return (
    <div className={cx('grid gap-2', className)}>
      <label htmlFor={id} className={hideLabel ? 'sr-only' : 'text-label text-soft'}>
        {label}
      </label>
      <div className="relative">
        <select
          id={id}
          value={value}
          onChange={(event) => onValueChange(event.target.value)}
          className="h-14 w-full cursor-pointer appearance-none truncate rounded-control bg-control pr-11 pl-4 text-body inset-ring inset-ring-edge transition-colors duration-200 hover:bg-control-hover"
        >
          {options.map((option) => (
            <option key={option.value} value={option.value} className="bg-panel">
              {option.label}
            </option>
          ))}
        </select>
        <Icon name="chevron" className="pointer-events-none absolute top-4.5 right-3.5 size-5" />
      </div>
    </div>
  );
}
