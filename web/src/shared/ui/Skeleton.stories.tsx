import type { Meta, StoryObj } from '@storybook/react-vite';
import { Skeleton } from './Skeleton';

const meta = { component: Skeleton } satisfies Meta<typeof Skeleton>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <div role="status" className="grid max-w-80 gap-3">
      <span className="sr-only">Loading</span>
      <Skeleton className="h-40" />
      <Skeleton className="h-6 w-3/4" />
      <Skeleton className="h-4 w-1/2" />
    </div>
  ),
};
