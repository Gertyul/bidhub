import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, fn, userEvent, waitFor } from 'storybook/test';
import { live, lots } from '@storybook-assets/lots';
import { LotCard, LotCardSkeleton } from './LotCard';

const meta = {
  component: LotCard,
  args: { lot: lots.globeTable, onOpen: fn(), onSavedChange: fn(), onRemindedChange: fn() },
  decorators: [
    (Story) => (
      <div className="lot-grid">
        <Story />
      </div>
    ),
  ],
} satisfies Meta<typeof LotCard>;

export default meta;
type Story = StoryObj<typeof meta>;

export const Cutouts: Story = {
  tags: ['screenshot'],
  render: () => (
    <>
      <LotCard lot={lots.globeTable} size="xl" />
      <LotCard lot={lots.helmet} size="tall" saved />
      <LotCard lot={lots.leafLamp} />
      <LotCard lot={{ ...lots.leafLamp, status: { phase: 'sold', soldLabel: 'Sold yesterday' } }} />
      <LotCard lot={lots.candelabrum} size="wide" />
    </>
  ),
};

const photoCards = () => (
  <>
    <LotCard lot={lots.quilt} size="xl" />
    <LotCard lot={lots.armchair} size="tall" />
    <LotCard lot={lots.teapot} />
    <LotCard lot={lots.quilt} />
    <LotCard lot={lots.teapot} size="wide" />
    <LotCard lot={lots.armchair} />
    <LotCard lot={lots.teapot} size="tall" />
  </>
);

export const Photos: Story = { tags: ['screenshot'], render: photoCards };

export const LoadingAndMissing: Story = {
  tags: ['screenshot'],
  render: () => (
    <>
      <LotCardSkeleton />
      <LotCard lot={{ ...lots.helmet, image: null }} />
      <LotCard lot={{ ...lots.candelabrum, image: null }} size="wide" />
    </>
  ),
};

export const Keyboard: Story = {
  play: async ({ args, canvas }) => {
    await userEvent.tab();
    await expect(canvas.getByRole('button', { name: 'Save lot 14' })).toHaveFocus();
    await userEvent.keyboard(' ');
    await expect(args.onSavedChange).toHaveBeenCalledWith(true);
    await userEvent.tab();
    await expect(canvas.getByRole('button', { name: 'Globe work table' })).toHaveFocus();
    await userEvent.keyboard('{Enter}');
    await expect(args.onOpen).toHaveBeenCalledOnce();
  },
};

export const Upcoming: Story = {
  args: { lot: lots.candelabrum, size: 'xl' },
  play: async ({ args, canvas }) => {
    const remind = canvas.getByRole('button', { name: 'Remind me' });
    remind.focus();
    await userEvent.keyboard('{Enter}');
    await expect(args.onRemindedChange).toHaveBeenCalledWith(true);
    await expect(args.onOpen).not.toHaveBeenCalled();
  },
};

export const Outbid: Story = {
  render: (args) => <LotCard {...args} lot={{ ...lots.globeTable, status: live(96, 'outbid') }} />,
  play: async ({ canvas }) => {
    await expect(canvas.getByText('Outbid')).toBeVisible();
    await expect(canvas.getByRole('timer')).toHaveTextContent(/1 minute 3\d seconds left/);
  },
};

export const BrokenPhoto: Story = {
  args: {
    lot: {
      ...lots.teapot,
      image: { kind: 'photo', src: '/missing.webp', smallSrc: 'data:image/webp;base64,AA==', alt: '' },
    },
  },
  play: async ({ canvas }) => {
    await waitFor(() => expect(canvas.getByText('No photo')).toBeVisible());
  },
};

export const PhotoKeepsProportions: Story = {
  render: photoCards,
  play: async ({ canvasElement }) => {
    const photos = Array.from(canvasElement.querySelectorAll('img'));
    await expect(photos).toHaveLength(7);
    for (const photo of photos) {
      const style = getComputedStyle(photo);
      const card = photo.closest('article')?.getBoundingClientRect();
      const box = photo.getBoundingClientRect();
      await expect(style.objectFit).toBe('cover');
      await expect(style.objectPosition).toBe('50% 50%');
      await expect([box.width, box.height]).toEqual([card?.width, card?.height]);
    }
  },
};
