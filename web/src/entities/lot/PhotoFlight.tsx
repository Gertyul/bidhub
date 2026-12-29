import { ViewTransition, type ReactNode } from 'react';
import './photoFlight.css';

export function PhotoFlight({ lotId, children }: { lotId: string | undefined; children: ReactNode }) {
  if (!lotId) return children;

  return (
    <ViewTransition name={`lot-photo-${lotId}`} default="none" share="photo-flight">
      {children}
    </ViewTransition>
  );
}
