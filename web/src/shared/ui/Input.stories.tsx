import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, userEvent } from 'storybook/test';
import { Stack } from '@storybook-assets/layout';
import { Input } from './Input';

const meta = {
  component: Input,
  args: { label: 'Email', placeholder: 'you@example.com' },
} satisfies Meta<typeof Input>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <Stack>
      <Input label="Email" placeholder="you@example.com" />
      <Input label="Lot title" defaultValue="Globe work table" hint="Up to 80 characters" />
      <Input label="Starting price" defaultValue="12.5" error="Whole dollars only, for example 12" />
      <Input label="Paddle" defaultValue="117" disabled />
    </Stack>
  ),
};

export const WithError: Story = {
  args: { error: 'Enter your email' },
  play: async ({ canvas }) => {
    const input = canvas.getByLabelText('Email');
    await userEvent.tab();
    await expect(input).toHaveFocus();
    await userEvent.type(input, 'ada@example.com');
    await expect(input).toHaveValue('ada@example.com');
    await expect(input).toBeInvalid();
    await expect(input).toHaveAccessibleDescription('Enter your email');
  },
};
