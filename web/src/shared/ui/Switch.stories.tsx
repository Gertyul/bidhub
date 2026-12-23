import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, fn, userEvent } from 'storybook/test';
import { Row } from '@storybook-assets/layout';
import { Switch } from './Switch';

const meta = {
  component: Switch,
  args: { children: 'Auto-bid', detail: 'Off', onCheckedChange: fn() },
} satisfies Meta<typeof Switch>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <Row>
      <Switch detail="Off">Auto-bid</Switch>
      <Switch detail="Up to $62,000" defaultChecked>
        Auto-bid
      </Switch>
      <Switch>Sound</Switch>
      <Switch detail="Bidding closed" disabled>
        Auto-bid
      </Switch>
    </Row>
  ),
};

export const Keyboard: Story = {
  play: async ({ args, canvas }) => {
    const control = canvas.getByRole('switch', { name: 'Auto-bid' });
    await expect(control).toHaveAccessibleDescription('Off');
    control.focus();
    await userEvent.keyboard(' ');
    await expect(control).toBeChecked();
    await userEvent.click(canvas.getByText('Auto-bid'));
    await expect(control).not.toBeChecked();
    await expect(args.onCheckedChange).toHaveBeenCalledTimes(2);
  },
};
