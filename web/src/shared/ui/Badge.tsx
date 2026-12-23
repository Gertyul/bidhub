import type { ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import './Badge.css';

export type BadgeProps = {
  tone?: 'neutral' | 'signal' | 'live';
  children: ReactNode;
  className?: string;
};

export function Badge({ tone = 'neutral', children, className }: BadgeProps) {
  return <span className={cx('badge', `badge--${tone}`, className)}>{children}</span>;
}
