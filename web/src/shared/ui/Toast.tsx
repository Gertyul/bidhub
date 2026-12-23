import { AnimatePresence, motion } from 'motion/react';
import { Toast as Primitive } from 'radix-ui';
import type { ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import { useReducedMotion } from '@/shared/lib/useReducedMotion';

export type ToastProviderProps = { children: ReactNode; placement?: 'bottom' | 'top' };

const placements = {
  bottom: 'bottom-7',
  top: 'top-25 lg:top-21',
};

export function ToastProvider({ children, placement = 'bottom' }: ToastProviderProps) {
  return (
    <Primitive.Provider duration={5000} label="Notification">
      {children}
      <Primitive.Viewport
        className={cx(
          'fixed inset-x-4 z-80 mx-auto grid w-fit max-w-[calc(100vw-32px)] justify-items-center gap-2',
          placements[placement],
        )}
      />
    </Primitive.Provider>
  );
}

export type ToastProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  children: ReactNode;
  action?: { label: string; onSelect: () => void };
  duration?: number;
};

export function Toast({ open, onOpenChange, children, action, duration = 5000 }: ToastProps) {
  const reducedMotion = useReducedMotion();
  const hidden = reducedMotion ? { opacity: 0 } : { opacity: 0, y: 90 };

  return (
    <AnimatePresence>
      {open && (
        <Primitive.Root asChild forceMount open duration={duration} onOpenChange={onOpenChange}>
          <motion.li
            initial={hidden}
            animate={{ opacity: 1, y: 0 }}
            exit={hidden}
            transition={{ duration: reducedMotion ? 0 : 0.5, ease: [0.2, 0.7, 0.1, 1] }}
            className="flex items-center gap-4 rounded-card bg-ink px-5 py-3.5 font-semibold text-inverse focus-visible:outline-offset-4"
          >
            <Primitive.Description>{children}</Primitive.Description>
            {action && (
              <Primitive.Action
                altText={action.label}
                onClick={action.onSelect}
                className="-my-2 min-h-11 px-1 underline underline-offset-4 focus-visible:outline-inverse focus-visible:outline-offset-0"
              >
                {action.label}
              </Primitive.Action>
            )}
          </motion.li>
        </Primitive.Root>
      )}
    </AnimatePresence>
  );
}
