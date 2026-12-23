import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, screen, userEvent, waitFor, within } from 'storybook/test';
import { Button } from './Button';
import { Dialog, DialogClose } from './Dialog';

const meta = {
  component: Dialog,
  args: {
    title: 'Freeze $62,000?',
    description: 'The full limit stays frozen in your wallet until the lot closes.',
    trigger: <Button>Start auto-bid</Button>,
    footer: (
      <>
        <DialogClose asChild>
          <Button>Cancel</Button>
        </DialogClose>
        <DialogClose asChild>
          <Button variant="light">Freeze and start</Button>
        </DialogClose>
      </>
    ),
  },
} satisfies Meta<typeof Dialog>;

export default meta;
type Story = StoryObj<typeof meta>;

export const Open: Story = {
  tags: ['screenshot'],
  args: { defaultOpen: true },
  play: async () => {
    const title = await screen.findByRole('heading', { name: 'Freeze $62,000?' });
    await expect(getComputedStyle(title).color).toBe(getComputedStyle(document.body).color);
  },
};

export const Keyboard: Story = {
  play: async ({ canvas }) => {
    const trigger = canvas.getByRole('button', { name: 'Start auto-bid' });
    trigger.focus();
    await userEvent.keyboard('{Enter}');
    const dialog = await screen.findByRole('dialog', { name: 'Freeze $62,000?' });
    await expect(dialog).toHaveAccessibleDescription(/stays frozen/);
    const buttons = within(dialog).getAllByRole('button');
    for (let step = 0; step <= buttons.length; step += 1) {
      await userEvent.tab();
      await expect(dialog).toContainElement(document.activeElement as HTMLElement);
    }
    await userEvent.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    await waitFor(() => expect(trigger).toHaveFocus());
  },
};
