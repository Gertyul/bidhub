import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect } from 'storybook/test';
import { Button } from './Button';
import { EmptyState } from './EmptyState';

const meta = {
  component: EmptyState,
  args: { title: 'Nothing on the wall matches that.' },
} satisfies Meta<typeof EmptyState>;

export default meta;
type Story = StoryObj<typeof meta>;

export const WithAction: Story = {
  tags: ['screenshot'],
  args: {
    description: 'Try another category, or look at every lot in the catalogue.',
    action: <Button>Clear all filters</Button>,
  },
  play: async ({ canvas }) => {
    await expect(canvas.getByRole('button', { name: 'Clear all filters' })).toBeVisible();
  },
};

export const TitleOnly: Story = { args: { title: 'No saved lots yet.' } };
