import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { expect, userEvent, waitFor } from 'storybook/test';
import { endsIn } from '@storybook-assets/lots';
import { Button } from '@/shared/ui/Button';
import { Countdown } from './Countdown';

const meta = {
  component: Countdown,
  args: { endsAt: endsIn(312), size: 'room' },
} satisfies Meta<typeof Countdown>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <div className="grid max-w-75 gap-8">
      <Countdown endsAt={endsIn(312)} size="room" />
      <Countdown endsAt={endsIn(18)} size="room" />
      <Countdown endsAt={endsIn(-1)} size="room" />
      <Countdown endsAt={endsIn(3734)} size="hero" />
      <Countdown endsAt={endsIn(738)} />
      <Countdown endsAt={endsIn(96)} />
    </div>
  ),
};

const wait = (milliseconds: number) => new Promise((resolve) => setTimeout(resolve, milliseconds));

const recordAnnouncements = (status: HTMLElement) => {
  const announcements: string[] = [];
  const observer = new MutationObserver(() => announcements.push(status.textContent));
  observer.observe(status, { childList: true, characterData: true, subtree: true });
  return announcements;
};

export const SilentEverySecond: Story = {
  render: () => <Countdown endsAt={endsIn(312)} size="room" />,
  play: async ({ canvas }) => {
    const timer = canvas.getByRole('timer');
    const spoken = () => timer.querySelector('.sr-only')?.textContent;
    const announcements = recordAnnouncements(canvas.getByRole('status'));
    const before = spoken();
    await expect(before).toMatch(/^5 minutes \d+ seconds? left$/);
    await wait(2200);
    await expect(spoken()).not.toBe(before);
    await expect(announcements).toEqual([]);
    await expect(timer).not.toHaveAttribute('aria-live');
    await expect(timer.closest('[aria-live], [role="status"], [role="alert"]')).toBeNull();
  },
};

export const AnnouncesTheLastSecondsOnce: Story = {
  render: () => <Countdown endsAt={endsIn(31.5)} size="room" />,
  play: async ({ canvas }) => {
    const status = canvas.getByRole('status');
    const announcements = recordAnnouncements(status);
    await waitFor(() => expect(status).toHaveTextContent('Last 30 seconds'), { timeout: 4000 });
    await wait(1500);
    await expect(announcements).toEqual(['Last 30 seconds']);
  },
};

function ExtendedCountdown() {
  const [endsAt, setEndsAt] = useState(() => endsIn(45));
  return (
    <div className="grid max-w-75 gap-6">
      <Countdown endsAt={endsAt} size="room" />
      <Button onClick={() => setEndsAt(endsAt + 30_000)}>Bid in the last seconds</Button>
    </div>
  );
}

export const Extended: Story = {
  render: () => <ExtendedCountdown />,
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getByRole('button'));
    await expect(canvas.getByRole('status')).toHaveTextContent('Extended by 30 seconds');
    await waitFor(() => expect(canvas.getByRole('status')).toBeEmptyDOMElement(), { timeout: 6000 });
  },
};

export const UsesServerTime: Story = {
  render: () => <Countdown endsAt={endsIn(60)} serverOffsetMs={30_000} size="room" />,
  play: async ({ canvas }) => {
    await expect(canvas.getByRole('timer')).toHaveTextContent(/^(30|29) seconds left/);
  },
};
