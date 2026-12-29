import type { ReactNode } from 'react';
import { revealCalmly } from '@/shared/lib/reveal';

type SectionHeadingProps = { id: string; title: string; children?: ReactNode };

export function SectionHeading({ id, title, children }: SectionHeadingProps) {
  return (
    <div ref={revealCalmly} className="page-heading">
      <h2 id={id} className="type-display">
        {title}
      </h2>
      {children && <p>{children}</p>}
    </div>
  );
}
