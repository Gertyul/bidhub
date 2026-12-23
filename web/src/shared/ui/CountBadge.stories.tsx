import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect } from 'storybook/test';
import { Row } from '@storybook-assets/layout';
import { CountBadge } from './CountBadge';

const meta = { component: CountBadge, args: { count: 12, label: 'lots' } } satisfies Meta<typeof CountBadge>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <Row>
      <CountBadge count={0} label="lots" />
      <CountBadge count={3} label="lots" />
      <CountBadge count={12} label="lots" selected />
      <CountBadge count={1204} label="lots" />
    </Row>
  ),
};

export const Default: Story = {
  play: async ({ canvasElement }) => {
    await expect(canvasElement).toHaveTextContent('12 lots');
  },
};
