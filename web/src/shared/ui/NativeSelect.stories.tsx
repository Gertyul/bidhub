import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, fn } from 'storybook/test';
import { NativeSelect } from './NativeSelect';

const options = [
  { value: 'starting', label: 'Starting soon' },
  { value: 'price-asc', label: 'Lowest price' },
];

const meta = {
  component: NativeSelect,
  args: { label: 'Sort by', options, value: 'starting', onValueChange: fn() },
} satisfies Meta<typeof NativeSelect>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: (args) => (
    <div className="grid w-75 gap-6">
      <NativeSelect {...args} />
      <NativeSelect {...args} hideLabel value="price-asc" />
    </div>
  ),
};

export const ReportsTheChoice: Story = {
  play: async ({ args, canvas, userEvent }) => {
    await userEvent.selectOptions(canvas.getByRole('combobox', { name: 'Sort by' }), 'Lowest price');
    await expect(args.onValueChange).toHaveBeenCalledWith('price-asc');
  },
};
