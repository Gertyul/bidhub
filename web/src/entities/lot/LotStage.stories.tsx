import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { expect, spyOn, userEvent, waitFor } from 'storybook/test';
import { lots } from '@storybook-assets/lots';
import { Button } from '@/shared/ui/Button';
import type { LotImage } from './lot';
import { LotStage } from './LotStage';

const { globeTable, leafLamp, teapot, armchair, quilt } = lots;

const meta = {
  component: LotStage,
  args: { image: globeTable.image, lotNumber: 14, className: 'h-screen' },
  argTypes: {
    light: {
      control: 'select',
      options: ['off', 'idle', 'leading', 'outbid', 'final', 'finalOutbid', 'sold'],
    },
    image: { control: false },
  },
  parameters: { layout: 'fullscreen' },
} satisfies Meta<typeof LotStage>;

export default meta;
type Story = StoryObj<typeof meta>;

const screenshot = ['screenshot', 'stage'];

export const Idle: Story = { tags: screenshot };
export const Leading: Story = { tags: screenshot, args: { light: 'leading' } };
export const Outbid: Story = { tags: screenshot, args: { light: 'outbid' } };
export const LastSeconds: Story = { tags: screenshot, args: { light: 'final' } };
export const LastSecondsOutbid: Story = { tags: screenshot, args: { light: 'finalOutbid' } };
export const Sold: Story = { tags: screenshot, args: { light: 'sold' } };
export const FirstScreen: Story = { tags: screenshot, args: { layout: 'hero' } };
export const WhitePhoto: Story = { tags: screenshot, args: { image: teapot.image, lotNumber: 72 } };
export const DarkPhoto: Story = {
  tags: screenshot,
  args: { image: armchair.image, lotNumber: 44, light: 'leading' },
};
export const PatternedPhoto: Story = {
  tags: screenshot,
  args: { image: quilt.image, lotNumber: 81, light: 'final' },
};

const withoutNormalMap: LotImage | null = globeTable.image && {
  ...globeTable.image,
  kind: 'cutout',
  normalSrc: null,
};

export const WithoutNormalMap: Story = { tags: screenshot, args: { image: withoutNormalMap } };
export const WithoutNormalMapOutbid: Story = {
  tags: screenshot,
  args: { image: withoutNormalMap, light: 'outbid' },
};

export const NoPhoto: Story = { tags: screenshot, args: { image: null } };

export const WithoutWebGl: Story = {
  tags: screenshot,
  args: { light: 'leading' },
  beforeEach: () => {
    spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
  },
  play: async ({ canvas }) => {
    await waitFor(() => expect(canvas.getByRole('img', { name: /Globe-shaped/ })).toBeVisible());
    await expect(canvas.getByRole('img', { name: /Globe-shaped/ }).tagName).toBe('IMG');
  },
};

export const Bids: Story = {
  render: function BidsExample(args) {
    const [bids, setBids] = useState(0);
    const [own, setOwn] = useState(false);
    const bid = (mine: boolean) => {
      setOwn(mine);
      setBids(bids + 1);
    };
    return (
      <LotStage
        {...args}
        light={bids === 0 ? 'idle' : own ? 'leading' : 'outbid'}
        lastBid={{ id: bids, own }}
      >
        <div className="absolute inset-x-0 bottom-6 flex justify-center gap-3">
          <Button variant="bid" onClick={() => bid(true)}>
            My bid
          </Button>
          <Button onClick={() => bid(false)}>Rival bid</Button>
        </div>
      </LotStage>
    );
  },
};

const wait = (milliseconds: number) => new Promise((resolve) => setTimeout(resolve, milliseconds));
const spyOnGl = (method: 'drawArrays' | 'deleteTexture' | 'deleteProgram' | 'uniform4f') =>
  spyOn(WebGL2RenderingContext.prototype, method);
const spies = new Map<string, ReturnType<typeof spyOnGl>>();
const watchGl = (...methods: Parameters<typeof spyOnGl>[0][]) => {
  for (const method of methods) spies.set(method, spyOnGl(method));
};
const callsOf = (method: Parameters<typeof spyOnGl>[0]) => spies.get(method)?.mock.calls ?? [];
const frames = () => callsOf('drawArrays').length;
const untilDrawn = () => waitFor(() => expect(frames()).toBeGreaterThan(1), { timeout: 10_000 });
const settle = () => wait(200);

export const PausesOffScreen: Story = {
  beforeEach: () => {
    watchGl('drawArrays');
  },
  render: (args) => (
    <>
      <LotStage {...args} className="h-75" />
      <div className="h-[300vh]" />
    </>
  ),
  play: async () => {
    await untilDrawn();
    window.scrollTo(0, document.body.scrollHeight);
    await settle();
    const paused = frames();
    await wait(500);
    await expect(frames()).toBe(paused);
    window.scrollTo(0, 0);
    await waitFor(() => expect(frames()).toBeGreaterThan(paused));
  },
};

export const PausesInHiddenTab: Story = {
  args: { className: 'h-75' },
  beforeEach: () => {
    watchGl('drawArrays');
    return () => {
      Reflect.deleteProperty(document, 'hidden');
    };
  },
  play: async () => {
    const setHidden = (hidden: boolean) => {
      Object.defineProperty(document, 'hidden', { configurable: true, get: () => hidden });
      document.dispatchEvent(new Event('visibilitychange'));
    };
    await untilDrawn();
    setHidden(true);
    const paused = frames();
    await wait(500);
    await expect(frames()).toBe(paused);
    setHidden(false);
    await waitFor(() => expect(frames()).toBeGreaterThan(paused));
  },
};

export const LimitsPixelRatio: Story = {
  args: { className: 'h-150 w-90' },
  beforeEach: () => {
    const original = Object.getOwnPropertyDescriptor(window, 'devicePixelRatio');
    Object.defineProperty(window, 'devicePixelRatio', { configurable: true, get: () => 3 });
    return () => {
      if (original) Object.defineProperty(window, 'devicePixelRatio', original);
    };
  },
  play: async ({ canvas }) => {
    const element = await canvas.findByRole<HTMLCanvasElement>('img');
    await waitFor(() => expect(element.width).toBeGreaterThan(300));
    await expect(element.width).toBeLessThanOrEqual(360 * 1.5);
    await expect(element.height).toBeLessThanOrEqual(600 * 1.5);
  },
};

export const ReleasesWebGl: Story = {
  beforeEach: () => {
    watchGl('drawArrays', 'deleteTexture', 'deleteProgram');
  },
  render: function ReleaseExample(args) {
    const [open, setOpen] = useState(true);
    return (
      <>
        <Button onClick={() => setOpen(false)}>Leave the room</Button>
        {open && <LotStage {...args} className="h-75" />}
      </>
    );
  },
  play: async ({ canvas }) => {
    const element = await canvas.findByRole<HTMLCanvasElement>('img');
    const context = element.getContext('webgl2');
    await untilDrawn();
    const deletedBefore = callsOf('deleteTexture').length;
    await userEvent.click(canvas.getByRole('button'));
    await waitFor(() => expect(context?.isContextLost()).toBe(true));
    await expect(callsOf('deleteTexture').length - deletedBefore).toBe(3);
    await expect(callsOf('deleteProgram').length).toBeGreaterThan(0);
    const stopped = frames();
    await wait(300);
    await expect(frames()).toBe(stopped);
  },
};

export const RecoversLostContext: Story = {
  args: { className: 'h-75' },
  beforeEach: () => {
    watchGl('drawArrays');
  },
  play: async ({ canvas }) => {
    const element = await canvas.findByRole<HTMLCanvasElement>('img');
    await untilDrawn();
    const extension = element.getContext('webgl2')?.getExtension('WEBGL_lose_context');
    extension?.loseContext();
    await settle();
    const lost = frames();
    await wait(300);
    await expect(frames()).toBe(lost);
    extension?.restoreContext();
    await waitFor(() => expect(frames()).toBeGreaterThan(lost), { timeout: 5000 });
  },
};

const objectBox = async (image: LotImage) => {
  const element = new Image();
  element.src = image.src;
  await element.decode();
  return element.naturalWidth / element.naturalHeight;
};

const objectSize = () => {
  const calls = callsOf('uniform4f');
  const [, , , width = 0, height = 1] = (calls[calls.length - 2 + (calls.length % 2)] ?? []) as number[];
  return { width, height };
};

export const PhotosKeepProportions: Story = {
  args: { className: 'h-75', image: teapot.image },
  beforeEach: () => {
    watchGl('uniform4f');
  },
  render: function ProportionsExample(args) {
    const [index, setIndex] = useState(0);
    const images = [teapot, armchair, quilt];
    return (
      <>
        <Button onClick={() => setIndex(index + 1)}>Next photo</Button>
        <LotStage {...args} image={images[index]?.image ?? null} />
      </>
    );
  },
  play: async ({ canvas, canvasElement }) => {
    const stage = canvasElement.querySelector('.lot-stage')?.getBoundingClientRect();
    for (const { image } of [teapot, armchair, quilt]) {
      if (!image) continue;
      const ratio = await objectBox(image);
      await waitFor(
        () => {
          const { width, height } = objectSize();
          return expect(width / height).toBeCloseTo(ratio, 3);
        },
        { timeout: 10_000 },
      );
      const { width, height } = objectSize();
      await expect(width).toBeLessThan(stage?.width ?? 0);
      await expect(height).toBeLessThan(stage?.height ?? 0);
      await userEvent.click(canvas.getByRole('button'));
    }
  },
};

export const LampOnStage: Story = { args: { image: leafLamp.image, lotNumber: 22 } };
