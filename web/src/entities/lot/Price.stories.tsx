import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, waitFor } from 'storybook/test';
import { Price } from './Price';

const meta = {
  component: Price,
  args: { cents: 4_850_000, size: 'hero' },
} satisfies Meta<typeof Price>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <div className="grid justify-items-start gap-6">
      <Price cents={12_750_000} size="room" />
      <Price cents={4_850_000} size="hero" />
      <Price cents={4_800} />
      <Price cents={12_345} />
    </div>
  ),
};

const hiddenTexts = (root: HTMLElement) =>
  Array.from(root.querySelectorAll('[aria-hidden="true"]'), (node) => node.textContent);

export const ReadAsOneAmount: Story = {
  play: async ({ canvas, canvasElement }) => {
    const spoken = canvas.getByText('$48,500');
    await expect(spoken.closest('[aria-hidden]')).toBeNull();
    await expect(hiddenTexts(canvasElement).join('')).toContain('0123456789');
    const clone = canvasElement.cloneNode(true) as HTMLElement;
    clone.querySelectorAll('[aria-hidden="true"], style, script').forEach((node) => node.remove());
    await expect(clone.textContent).toBe('$48,500');
  },
};

export const ShowsTheRightDigits: Story = {
  args: { cents: 90_817_200 },
  play: async ({ canvasElement }) => {
    const windows = Array.from(canvasElement.querySelectorAll('.price__digit'));
    await waitFor(() => {
      const shown = windows.map((frame) => {
        const box = frame.getBoundingClientRect();
        const middle = box.y + box.height / 2;
        return Array.from(frame.querySelectorAll('.price__face')).find((face) => {
          const faceBox = face.getBoundingClientRect();
          return faceBox.top <= middle && faceBox.bottom > middle;
        })?.textContent;
      });
      return expect(shown.join('')).toBe('908172');
    });
  },
};
