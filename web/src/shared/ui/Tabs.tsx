import { Tabs as Primitive } from 'radix-ui';
import type { ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import { CountBadge } from './CountBadge';

export type TabItem = {
  value: string;
  label: string;
  count?: number;
  disabled?: boolean;
  content: ReactNode;
};

export type TabsProps = {
  label: string;
  items: TabItem[];
  value?: string;
  defaultValue?: string;
  onValueChange?: (value: string) => void;
  className?: string;
};

export function Tabs({ label, items, className, ...root }: TabsProps) {
  return (
    <Primitive.Root {...root} className={className}>
      <Primitive.List aria-label={label} className="flex gap-1 overflow-x-auto [scrollbar-width:none]">
        {items.map((item) => (
          <Primitive.Trigger
            key={item.value}
            value={item.value}
            disabled={item.disabled ?? false}
            className="group inline-flex h-11 flex-none items-center gap-2 border-b-2 border-transparent px-3.25 text-label text-soft transition-colors duration-200 focus-visible:-outline-offset-2 enabled:hover:text-ink disabled:cursor-default disabled:opacity-45 data-[state=active]:border-ink data-[state=active]:font-semibold data-[state=active]:text-ink"
          >
            <span
              className="grid after:invisible after:h-0 after:overflow-hidden after:font-semibold after:content-[attr(data-label)]"
              data-label={item.label}
            >
              {item.label}
            </span>
            {item.count !== undefined && (
              <CountBadge
                count={item.count}
                className="group-data-[state=active]:bg-[#ffffff45] group-data-[state=active]:text-ink-bright"
              />
            )}
          </Primitive.Trigger>
        ))}
      </Primitive.List>
      {items.map((item) => (
        <Primitive.Content key={item.value} value={item.value} className={cx('pt-6')}>
          {item.content}
        </Primitive.Content>
      ))}
    </Primitive.Root>
  );
}
