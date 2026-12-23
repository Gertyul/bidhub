import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, fn, userEvent } from 'storybook/test';
import { Row } from '@storybook-assets/layout';
import { Button } from './Button';

const meta = {
  component: Button,
  args: { children: 'Place bid', variant: 'bid', onClick: fn() },
} satisfies Meta<typeof Button>;

export default meta;
type Story = StoryObj<typeof meta>;

export const States: Story = {
  tags: ['screenshot'],
  render: () => (
    <div className="grid gap-6">
      <Row>
        <Button variant="bid">Place bid</Button>
        <Button variant="outline">Enter the saleroom</Button>
        <Button variant="light">List an object</Button>
      </Row>
      <Row>
        <Button variant="bid" size="large">
          Bid $48,750
        </Button>
        <Button variant="bid" size="small">
          Enter
        </Button>
        <Button size="small">Remind me</Button>
      </Row>
      <Row>
        <Button variant="bid" sending>
          Sending your bid…
        </Button>
        <Button variant="bid" disabled>
          Bidding closed
        </Button>
      </Row>
    </div>
  ),
};

export const Default: Story = {
  play: async ({ args, canvas }) => {
    const button = canvas.getByRole('button', { name: 'Place bid' });
    button.focus();
    await userEvent.keyboard('{Enter}');
    await userEvent.keyboard(' ');
    await userEvent.click(button);
    await expect(args.onClick).toHaveBeenCalledTimes(3);
  },
};

export const Sending: Story = {
  args: { sending: true, children: 'Sending your bid…' },
  play: async ({ args, canvas }) => {
    const button = canvas.getByRole('button');
    button.focus();
    await userEvent.keyboard('{Enter}');
    await userEvent.click(button);
    await expect(args.onClick).not.toHaveBeenCalled();
    await expect(button).toHaveFocus();
    await expect(button).toHaveAttribute('aria-busy', 'true');
  },
};

export const DisabledSubmit: Story = {
  args: { disabled: true, type: 'submit' },
  render: (args) => (
    <form aria-label="Bid" onSubmit={(event) => event.currentTarget.setAttribute('data-submitted', '')}>
      <Button {...args} />
    </form>
  ),
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getByRole('button'));
    await expect(canvas.getByRole('form')).not.toHaveAttribute('data-submitted');
  },
};
