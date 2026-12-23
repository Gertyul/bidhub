import type { ReactNode } from 'react';

export function Row({ children }: { children: ReactNode }) {
  return <div className="flex flex-wrap items-center gap-4">{children}</div>;
}

export function Stack({ children }: { children: ReactNode }) {
  return <div className="grid max-w-105 gap-6">{children}</div>;
}
