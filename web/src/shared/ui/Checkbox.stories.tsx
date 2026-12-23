import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, fn, userEvent } from 'storybook/test';
import { Stack } from '@storybook-assets/layout';
import { Checkbox } from './Checkbox';

const meta = {
  component: Checkbox,
  args: { children: 'Email me before the room opens', onCheckedChange: fn() },
} satisfies Meta<typeof Checkbox>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <Stack>
      <Checkbox>Not selected</Checkbox>
      <Checkbox defaultChecked>Selected</Checkbox>
      <Checkbox defaultChecked="indeterminate">Partly selected</Checkbox>
      <Checkbox disabled>Unavailable</Checkbox>
      <Checkbox disabled defaultChecked>
        Selected and unavailable
      </Checkbox>
    </Stack>
  ),
};

export const Keyboard: Story = {
  play: async ({ args, canvas }) => {
    const checkbox = canvas.getByRole('checkbox', { name: 'Email me before the room opens' });
    checkbox.focus();
    await userEvent.keyboard(' ');
    await expect(checkbox).toBeChecked();
    await userEvent.click(canvas.getByText('Email me before the room opens'));
    await expect(checkbox).not.toBeChecked();
    await expect(args.onCheckedChange).toHaveBeenCalledTimes(2);
  },
};
