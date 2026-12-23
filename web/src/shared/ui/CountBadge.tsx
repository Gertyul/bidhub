import { cx } from '@/shared/lib/cx';

export type CountBadgeProps = {
  count: number;
  label?: string;
  selected?: boolean;
  className?: string;
};

export function CountBadge({ count, label, selected = false, className }: CountBadgeProps) {
  return (
    <span
      className={cx(
        'type-figures inline-grid h-6 min-w-7 place-items-center rounded-count px-1.5 text-small leading-none font-semibold transition-colors duration-200',
        selected
          ? 'bg-[#ffffff45] text-ink-bright'
          : count === 0
            ? 'bg-[#ffffff0d] text-mute'
            : 'bg-[#ffffff17] text-[#c9cfcc] group-hover:bg-[#ffffff26]',
        className,
      )}
    >
      {count.toLocaleString('en-US')}
      {label && <span className="sr-only"> {label}</span>}
    </span>
  );
}
