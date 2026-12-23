import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { expect, fn, userEvent } from 'storybook/test';
import { bidLimits, type BidDraft } from './bidDraft';
import { BidStepper, type BidStepperProps } from './BidStepper';

const limits = bidLimits(4_850_000, 6_000_000);

function StepperExample({ draft: initial, onDraftChange, ...rest }: BidStepperProps) {
  const [draft, setDraft] = useState(initial);
  const change = (next: BidDraft) => {
    setDraft(next);
    onDraftChange(next);
  };
  return <BidStepper {...rest} draft={draft} onDraftChange={change} />;
}

const meta = {
  component: BidStepper,
  args: {
    limits,
    draft: { source: 'steps', cents: 0 },
    onDraftChange: fn(),
    onSubmit: fn(),
    className: 'w-fit',
  },
  render: (args) => <StepperExample {...args} />,
} satisfies Meta<typeof BidStepper>;

export default meta;
type Story = StoryObj<typeof meta>;

const ignore = () => undefined;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <div className="grid justify-items-start gap-6 pt-12 *:max-w-full lg:gap-8">
      <BidStepper draft={{ source: 'typed', text: '100' }} limits={limits} onDraftChange={ignore} />
      <BidStepper draft={{ source: 'steps', cents: 0 }} limits={limits} onDraftChange={ignore} />
      <BidStepper draft={{ source: 'steps', cents: 0 }} limits={limits} onDraftChange={ignore} closed />
      <BidStepper
        variant="quick"
        draft={{ source: 'quick', multiplier: 2 }}
        limits={limits}
        onDraftChange={ignore}
      />
      <div className="pt-10">
        <BidStepper
          variant="quick"
          draft={{ source: 'typed', text: '90,000' }}
          limits={limits}
          onDraftChange={ignore}
        />
      </div>
    </div>
  ),
};

export const StepByStep: Story = {
  play: async ({ canvas }) => {
    const input = canvas.getByRole('textbox', { name: 'Your bid in dollars' });
    const lower = canvas.getByRole('button', { name: 'One step lower' });
    const higher = canvas.getByRole('button', { name: 'One step higher' });
    const field = higher.parentElement?.getBoundingClientRect();
    await expect(higher.getBoundingClientRect().right).toBeLessThanOrEqual((field?.right ?? 0) + 0.5);
    await expect(input).toHaveValue('48,750');
    await expect(lower).toHaveAttribute('aria-disabled', 'true');
    higher.focus();
    await userEvent.keyboard('{Enter}');
    await expect(input).toHaveValue('49,000');
    await expect(higher).toHaveFocus();
    await userEvent.click(lower);
    await userEvent.click(lower);
    await expect(input).toHaveValue('48,750');
  },
};

export const TypedAmount: Story = {
  play: async ({ args, canvas }) => {
    const input = canvas.getByRole('textbox');
    await userEvent.click(input);
    await userEvent.clear(input);
    await userEvent.type(input, '100');
    await expect(canvas.getByRole('status')).toHaveTextContent('Minimum bid is $48,750');
    await expect(input).toBeInvalid();
    await userEvent.clear(input);
    await userEvent.type(input, '12.50');
    await expect(canvas.getByRole('status')).toHaveTextContent('Whole dollars only, for example 48,750');
    await userEvent.clear(input);
    await userEvent.type(input, '70000');
    await expect(canvas.getByRole('status')).toHaveTextContent('You have $60,000 free in your wallet');
    await userEvent.clear(input);
    await userEvent.type(input, '52000{Enter}');
    await expect(args.onSubmit).toHaveBeenCalledOnce();
    await userEvent.tab();
    await expect(input).toHaveValue('52,000');
    await expect(canvas.getByRole('status')).toBeEmptyDOMElement();
  },
};

export const QuickAmounts: Story = {
  args: { variant: 'quick', draft: { source: 'quick', multiplier: 1 } },
  play: async ({ canvas }) => {
    await expect(canvas.getByRole('group', { name: 'Raise by' })).toBeVisible();
    await userEvent.tab();
    await userEvent.tab();
    await userEvent.keyboard('{Enter}');
    await expect(canvas.getByRole('button', { name: '+$500' })).toHaveAttribute('aria-pressed', 'true');
    const own = canvas.getByRole('textbox', { name: 'Your own amount' });
    await userEvent.type(own, '55000');
    await expect(canvas.getByRole('button', { name: '+$500' })).toHaveAttribute('aria-pressed', 'false');
    await userEvent.clear(own);
    await expect(canvas.getByRole('button', { name: '+$250' })).toHaveAttribute('aria-pressed', 'true');
  },
};

export const Closed: Story = {
  args: { variant: 'quick', closed: true, draft: { source: 'quick', multiplier: 1 } },
  play: async ({ args, canvas }) => {
    await userEvent.click(canvas.getByRole('button', { name: '+$500' }));
    await userEvent.type(canvas.getByRole('textbox'), '50000{Enter}');
    await expect(args.onDraftChange).not.toHaveBeenCalled();
    await expect(args.onSubmit).not.toHaveBeenCalled();
  },
};
