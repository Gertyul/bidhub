import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { expect, fn, screen, userEvent, waitFor } from 'storybook/test';
import { Button } from './Button';
import { Toast, ToastProvider, type ToastProps } from './Toast';

function ToastExample({ open: initiallyOpen, onOpenChange, ...toast }: ToastProps) {
  const [open, setOpen] = useState(initiallyOpen);
  return (
    <ToastProvider>
      <Button onClick={() => setOpen(true)}>Save lot 14</Button>
      <Toast
        {...toast}
        open={open}
        onOpenChange={(next) => {
          setOpen(next);
          onOpenChange(next);
        }}
      />
    </ToastProvider>
  );
}

const undo = fn();

const meta = {
  component: Toast,
  args: {
    open: false,
    onOpenChange: fn(),
    children: 'Lot 14 saved',
    action: { label: 'Undo', onSelect: undo },
  },
  render: (args) => <ToastExample {...args} />,
} satisfies Meta<typeof Toast>;

export default meta;
type Story = StoryObj<typeof meta>;

export const Open: Story = {
  tags: ['screenshot'],
  args: { open: true, duration: 600_000 },
  play: async () => {
    const toast = (await screen.findByRole('button', { name: 'Undo' })).closest('li');
    await waitFor(() => expect(toast).toHaveStyle({ opacity: '1' }), { timeout: 3000 });
  },
};

export const ClosesByItself: Story = {
  args: { duration: 300 },
  play: async ({ args, canvas }) => {
    await userEvent.click(canvas.getByRole('button', { name: 'Save lot 14' }));
    await userEvent.unhover(canvas.getByRole('button', { name: 'Save lot 14' }));
    await expect(await screen.findByRole('button', { name: 'Undo' })).toBeInTheDocument();
    await waitFor(() => expect(args.onOpenChange).toHaveBeenCalledWith(false), { timeout: 3000 });
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Undo' })).not.toBeInTheDocument(), {
      timeout: 3000,
    });
  },
};

export const Keyboard: Story = {
  args: { duration: 600_000 },
  play: async ({ canvas }) => {
    undo.mockClear();
    canvas.getByRole('button', { name: 'Save lot 14' }).focus();
    await userEvent.keyboard('{Enter}');
    const action = await screen.findByRole('button', { name: 'Undo' });
    action.focus();
    await userEvent.keyboard('{Enter}');
    await expect(undo).toHaveBeenCalledOnce();
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Undo' })).not.toBeInTheDocument(), {
      timeout: 3000,
    });
  },
};
