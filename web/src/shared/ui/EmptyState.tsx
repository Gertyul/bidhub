import type { ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';

export type EmptyStateProps = {
  title: string;
  description?: string;
  action?: ReactNode;
  className?: string;
};

export function EmptyState({ title, description, action, className }: EmptyStateProps) {
  return (
    <div className={cx('grid justify-items-center px-4 py-22.5 text-center', className)}>
      <p className="type-display text-heading text-balance">{title}</p>
      {description && <p className="mt-3 max-w-[46ch] text-soft">{description}</p>}
      {action && <div className="mt-6">{action}</div>}
    </div>
  );
}
