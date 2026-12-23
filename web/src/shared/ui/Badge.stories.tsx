import type { Meta, StoryObj } from '@storybook/react-vite';
import { Row } from '@storybook-assets/layout';
import { Badge } from './Badge';

const meta = { component: Badge, args: { children: 'Live', tone: 'live' } } satisfies Meta<typeof Badge>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <Row>
      <Badge tone="live">Live</Badge>
      <Badge tone="signal">You lead</Badge>
      <Badge>
        <s aria-hidden="true">117</s> Outbid
      </Badge>
      <Badge>Sold</Badge>
    </Row>
  ),
};
