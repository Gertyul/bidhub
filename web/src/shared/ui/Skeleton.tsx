import type { CSSProperties } from 'react';
import { cx } from '@/shared/lib/cx';
import './Skeleton.css';

export type SkeletonProps = { className?: string; style?: CSSProperties };

export function Skeleton({ className, style }: SkeletonProps) {
  return <span aria-hidden="true" className={cx('skeleton block', className)} style={style} />;
}
