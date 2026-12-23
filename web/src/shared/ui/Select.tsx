import { Select as Primitive } from 'radix-ui';
import { useId } from 'react';
import { cx } from '@/shared/lib/cx';
import { Icon } from './Icon';

export type SelectOption = { value: string; label: string; disabled?: boolean };

export type SelectProps = {
  label: string;
  hideLabel?: boolean;
  options: SelectOption[];
  value?: string;
  defaultValue?: string;
  placeholder?: string;
  disabled?: boolean;
  onValueChange?: (value: string) => void;
  className?: string;
};

export function Select({
  label,
  hideLabel = false,
  options,
  placeholder,
  className,
  disabled = false,
  ...root
}: SelectProps) {
  const id = useId();

  return (
    <div className={cx('grid gap-2', className)}>
      <span id={`${id}-label`} className={hideLabel ? 'sr-only' : 'text-label text-soft'}>
        {label}
      </span>
      <Primitive.Root {...root} disabled={disabled}>
        <Primitive.Trigger
          id={id}
          aria-labelledby={`${id}-label ${id}`}
          className="group flex h-14 items-center justify-between gap-3 rounded-control bg-control px-4 text-body inset-ring inset-ring-edge transition-colors duration-200 hover:bg-control-hover data-[disabled]:opacity-45"
        >
          <span className="truncate group-data-[placeholder]:text-placeholder">
            <Primitive.Value placeholder={placeholder} />
          </span>
          <Primitive.Icon className="transition-transform duration-250 ease-stage group-data-[state=open]:rotate-180">
            <Icon name="chevron" />
          </Primitive.Icon>
        </Primitive.Trigger>
        <Primitive.Portal>
          <Primitive.Content
            position="popper"
            sideOffset={8}
            className="z-50 max-h-(--radix-select-content-available-height) min-w-(--radix-select-trigger-width) overflow-hidden rounded-panel bg-panel shadow-panel"
          >
            <Primitive.Viewport className="p-1.5">
              {options.map((option) => (
                <Primitive.Item
                  key={option.value}
                  value={option.value}
                  disabled={option.disabled ?? false}
                  className="flex min-h-11 cursor-pointer items-center justify-between gap-4 rounded-control px-3 text-label text-soft outline-none data-[disabled]:cursor-default data-[disabled]:opacity-45 data-[highlighted]:bg-control-hover data-[highlighted]:text-ink data-[highlighted]:inset-ring data-[highlighted]:inset-ring-edge-strong data-[state=checked]:font-semibold data-[state=checked]:text-ink"
                >
                  <Primitive.ItemText>{option.label}</Primitive.ItemText>
                  <Primitive.ItemIndicator>
                    <Icon name="check" />
                  </Primitive.ItemIndicator>
                </Primitive.Item>
              ))}
            </Primitive.Viewport>
          </Primitive.Content>
        </Primitive.Portal>
      </Primitive.Root>
    </div>
  );
}
