import type { Meta, StoryObj } from '@storybook/react-vite';
import { MemoryRouter } from 'react-router';
import { expect, fn, userEvent, waitFor } from 'storybook/test';
import { live, lots } from '@storybook-assets/lots';
import { LotCard, LotCardSkeleton } from './LotCard';

const actions = { onSavedChange: fn(), onRemindedChange: fn() };

const meta = {
  component: LotCard,
  args: { lot: lots.globeTable, onOpen: fn(), ...actions },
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
      <LotCard {...actions} lot={lots.globeTable} size="xl" />
      <LotCard {...actions} lot={lots.helmet} size="tall" saved />
      <LotCard {...actions} lot={lots.leafLamp} />
      <LotCard
        {...actions}
        lot={{ ...lots.leafLamp, status: { phase: 'sold', soldLabel: 'Sold yesterday' } }}
      />
      <LotCard {...actions} lot={lots.candelabrum} size="wide" />
    </>
  ),
};

const photoCards = () => (
  <>
    <LotCard {...actions} lot={lots.quilt} size="xl" />
    <LotCard {...actions} lot={lots.armchair} size="tall" />
    <LotCard {...actions} lot={lots.teapot} />
    <LotCard {...actions} lot={lots.quilt} />
    <LotCard {...actions} lot={lots.teapot} size="wide" />
    <LotCard {...actions} lot={lots.armchair} />
    <LotCard {...actions} lot={lots.teapot} size="tall" />
  </>
);

export const Photos: Story = { tags: ['screenshot'], render: photoCards };

export const LoadingAndMissing: Story = {
  tags: ['screenshot'],
  render: () => (
    <>
      <LotCardSkeleton />
      <LotCard {...actions} lot={{ ...lots.helmet, image: null }} />
      <LotCard {...actions} lot={{ ...lots.candelabrum, image: null }} size="wide" />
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
    const photos = Array.from(canvasElement.querySelectorAll<HTMLImageElement>('.lot-card__object img'));
    await expect(photos).toHaveLength(7);
    for (const photo of photos) {
      await photo.decode();
      const card = photo.closest('article')?.getBoundingClientRect();
      const box = photo.getBoundingClientRect();
      await expect(box.width / box.height).toBeCloseTo(photo.naturalWidth / photo.naturalHeight, 1);
      await expect(box.top).toBeGreaterThanOrEqual((card?.top ?? 0) - 1);
      await expect(box.bottom).toBeLessThanOrEqual((card?.bottom ?? 0) + 1);
      await expect(box.left).toBeGreaterThanOrEqual((card?.left ?? 0) - 1);
      await expect(box.right).toBeLessThanOrEqual((card?.right ?? 0) + 1);
    }
  },
};

export const PhotoNumberMatchesOthers: Story = {
  render: () => (
    <>
      <LotCard {...actions} lot={lots.helmet} size="tall" />
      <LotCard {...actions} lot={lots.armchair} size="tall" />
    </>
  ),
  play: async ({ canvasElement }) => {
    const [other, photo] = Array.from(canvasElement.querySelectorAll('article')).map((card) => {
      const number = card.querySelector('.lot-card__number');
      if (!number) throw new Error('The card has no number.');
      const { fontFamily, fontSize, zIndex } = getComputedStyle(number);
      const box = card.getBoundingClientRect();
      const { left, top } = number.getBoundingClientRect();
      return { zIndex, look: { fontFamily, fontSize, left: left - box.left, top: top - box.top } };
    });
    await expect(photo?.look).toEqual(other?.look);
    await expect(photo?.zIndex).toBe('1');
  },
};

const publicLot = {
  ...lots.helmet,
  status: { phase: 'upcoming', startsLabel: 'Tomorrow, 3:30 PM' },
} as const;

export const LinkWithoutActions: Story = {
  render: () => (
    <MemoryRouter>
      <LotCard lot={publicLot} href="/lots/31" />
    </MemoryRouter>
  ),
  play: async ({ canvas }) => {
    await expect(canvas.getByRole('link', { name: publicLot.title })).toHaveAttribute('href', '/lots/31');
    await expect(canvas.queryByRole('button')).not.toBeInTheDocument();
    await expect(canvas.getByText('Tomorrow, 3:30 PM')).toBeVisible();
  },
};
