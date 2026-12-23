import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, userEvent } from 'storybook/test';
import { Tabs } from './Tabs';

const meta = {
  component: Tabs,
  args: {
    label: 'Category',
    defaultValue: 'all',
    items: [
      { value: 'all', label: 'All', count: 20, content: 'Every lot in the catalogue.' },
      { value: 'furniture', label: 'Furniture', count: 3, content: 'Tables and chairs.' },
      { value: 'glass', label: 'Glass', count: 0, content: 'No glass this week.' },
      { value: 'private', label: 'Private sales', disabled: true, content: 'By invitation.' },
    ],
  },
} satisfies Meta<typeof Tabs>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = { tags: ['screenshot'] };

export const Keyboard: Story = {
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getByRole('tab', { name: 'All 20' }));
    await userEvent.keyboard('{ArrowRight}');
    await expect(canvas.getByRole('tab', { name: 'Furniture 3' })).toHaveFocus();
    await expect(canvas.getByRole('tabpanel')).toHaveTextContent('Tables and chairs.');
    await userEvent.keyboard('{End}');
    await expect(canvas.getByRole('tab', { name: 'Glass 0' })).toHaveFocus();
    await userEvent.keyboard('{ArrowRight}');
    await expect(canvas.getByRole('tab', { name: 'All 20' })).toHaveAttribute('aria-selected', 'true');
  },
};
