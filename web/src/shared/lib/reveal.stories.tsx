import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, spyOn, waitFor } from 'storybook/test';
import { revealLot } from './reveal';

const names = ['First', 'Second', 'Third', 'Fourth', 'Fifth', 'Sixth'];

function Column() {
  return (
    <div className="grid gap-4">
      {names.map((name) => (
        <div key={name} ref={revealLot} data-testid={name} className="h-[70vh] bg-panel p-6">
          <p data-reveal-object="cutout">{name}</p>
        </div>
      ))}
    </div>
  );
}

const meta = { component: Column } satisfies Meta<typeof Column>;

export default meta;
type Story = StoryObj<typeof meta>;

const opacityOf = (element: HTMLElement) => Number(getComputedStyle(element).opacity);

const shown = names.map(() => 1);

const settle = () => new Promise((resolve) => setTimeout(resolve, 150));

const scrollSlowlyTo = async (y: number) => {
  while (window.scrollY < y) {
    window.scrollTo(0, Math.min(y, window.scrollY + 12));
    await new Promise(requestAnimationFrame);
  }
};

export const OnScroll: Story = {
  play: async ({ canvas }) => {
    window.scrollTo(0, 0);
    const first = canvas.getByTestId('First');
    const third = canvas.getByTestId('Third');
    await expect(opacityOf(first)).toBe(1);
    await waitFor(() => expect(opacityOf(third)).toBe(0));
    await expect(first.getAnimations()).toHaveLength(0);

    await scrollSlowlyTo(third.offsetTop - window.innerHeight + 200);
    await waitFor(() => expect(third.getAnimations()).toHaveLength(1));
    await waitFor(() => expect(opacityOf(third)).toBe(1), { timeout: 3000 });

    window.scrollTo(0, 0);
    await settle();
    await scrollSlowlyTo(third.offsetTop - window.innerHeight + 200);
    await settle();
    await expect(third.getAnimations()).toHaveLength(0);
    await expect(opacityOf(third)).toBe(1);
  },
};

export const JumpToTheEnd: Story = {
  play: async ({ canvas }) => {
    window.scrollTo(0, 0);
    await waitFor(() => expect(opacityOf(canvas.getByTestId('Sixth'))).toBe(0));
    window.scrollTo(0, document.documentElement.scrollHeight);
    const sixth = canvas.getByTestId('Sixth');
    await waitFor(() => expect(sixth.getAnimations()).toHaveLength(1));
    await expect(opacityOf(sixth)).toBeGreaterThanOrEqual(0.4);
    await waitFor(() => expect(names.map((name) => opacityOf(canvas.getByTestId(name)))).toEqual(shown), {
      timeout: 3000,
    });
  },
};

export const KeyboardFocus: Story = {
  play: async ({ canvas }) => {
    window.scrollTo(0, 0);
    const last = canvas.getByTestId('Sixth');
    await waitFor(() => expect(opacityOf(last)).toBe(0));
    last.tabIndex = -1;
    last.focus({ preventScroll: true });
    await waitFor(() => expect(opacityOf(last)).toBe(1), { timeout: 3000 });
  },
};

export const ObserverNeverReports: Story = {
  beforeEach: () => {
    spyOn(IntersectionObserver.prototype, 'observe').mockImplementation(() => undefined);
  },
  play: async ({ canvas }) => {
    await settle();
    for (const name of names) await expect(opacityOf(canvas.getByTestId(name))).toBe(1);
  },
};

export const ReducedMotion: Story = {
  beforeEach: () => {
    spyOn(window, 'matchMedia').mockReturnValue({ matches: true } as MediaQueryList);
  },
  play: async ({ canvas }) => {
    await settle();
    for (const name of names) await expect(canvas.getByTestId(name)).not.toHaveAttribute('data-reveal');
  },
};
