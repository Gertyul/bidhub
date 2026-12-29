import { revealCalmly } from '@/shared/lib/reveal';
import './HowItWorks.css';

const rules = [
  {
    title: 'Every lot is checked',
    text: 'A seller sends photos, a description and a starting price. A lot gets its number and opening time only after a moderator approves it.',
  },
  {
    title: 'Each bid is a full step higher',
    text: 'The step grows with the price: $1 below $50, $100 from $5,000, $1,000 from $100,000.',
  },
  {
    title: 'The last seconds are fair',
    text: 'A bid in the last 30 seconds adds 30 more, so there is always time to answer.',
  },
  {
    title: 'Auto-bid does not overpay',
    text: 'You set a maximum and that amount is held. Auto-bid stays one step above your rival and never goes over your maximum.',
  },
  {
    title: 'The seller waits for delivery',
    text: 'The payment is held until you confirm that the lot has arrived, or for 14 days after shipping. Then the seller receives it minus a 5% fee.',
  },
  {
    title: 'A dispute stops the payment',
    text: 'If something is wrong with the lot, open a dispute before you confirm delivery. A moderator decides who gets the money.',
  },
];

export function HowItWorks() {
  return (
    <section id="how-it-works" className="page-section how" aria-labelledby="how-title">
      <div className="how__intro">
        <h2 ref={revealCalmly} id="how-title" className="type-display">
          How it works
        </h2>
        <p ref={revealCalmly}>
          BidHub is a demo. You bid with a virtual balance, and no real money changes hands.
        </p>
      </div>
      <dl>
        {rules.map(({ title, text }) => (
          <div key={title} ref={revealCalmly}>
            <dt className="type-display">{title}</dt>
            <dd>{text}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}
