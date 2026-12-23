import { Dialog as Primitive } from 'radix-ui';
import type { ReactNode } from 'react';
import { cx } from '@/shared/lib/cx';
import './Dialog.css';
import { Icon } from './Icon';

export type DialogProps = {
  title: string;
  description?: string;
  children?: ReactNode;
  footer?: ReactNode;
  trigger?: ReactNode;
  open?: boolean;
  defaultOpen?: boolean;
  onOpenChange?: (open: boolean) => void;
  className?: string;
};

export const DialogClose = Primitive.Close;

export function Dialog({ title, description, children, footer, trigger, className, ...root }: DialogProps) {
  return (
    <Primitive.Root {...root}>
      {trigger && <Primitive.Trigger asChild>{trigger}</Primitive.Trigger>}
      <Primitive.Portal>
        <Primitive.Overlay className="dialog-overlay fixed inset-0 z-40 grid place-items-center overflow-y-auto overscroll-contain bg-scrim p-4">
          <Primitive.Content
            {...(description ? {} : { 'aria-describedby': undefined })}
            className={cx(
              'dialog-content relative w-full max-w-130 rounded-panel bg-dialog px-5 pt-5.5 pb-6 shadow-dialog sm:px-10 sm:pt-11 sm:pb-9',
              className,
            )}
          >
            <Primitive.Title className="type-display pr-10 text-[32px] text-balance sm:text-headline">
              {title}
            </Primitive.Title>
            {description && (
              <Primitive.Description className="mt-3 text-soft">{description}</Primitive.Description>
            )}
            {children && <div className="mt-6">{children}</div>}
            {footer && <div className="mt-7 flex flex-wrap gap-2.5 *:flex-1">{footer}</div>}
            <Primitive.Close
              aria-label="Close"
              className="absolute top-2.5 right-2.5 grid size-11 place-items-center rounded-control transition-colors duration-200 hover:bg-control-hover"
            >
              <Icon name="close" />
            </Primitive.Close>
          </Primitive.Content>
        </Primitive.Overlay>
      </Primitive.Portal>
    </Primitive.Root>
  );
}
