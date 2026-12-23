const dollars = (amount: number) => amount * 100;

const steps = [
  { below: dollars(50), step: dollars(1) },
  { below: dollars(200), step: dollars(5) },
  { below: dollars(1_000), step: dollars(10) },
  { below: dollars(5_000), step: dollars(50) },
  { below: dollars(20_000), step: dollars(100) },
  { below: dollars(50_000), step: dollars(250) },
  { below: dollars(100_000), step: dollars(500) },
];

const largestStep = dollars(1_000);

export const bidStep = (priceCents: number) =>
  steps.find(({ below }) => priceCents < below)?.step ?? largestStep;

export const raiseByStep = (cents: number) => cents + bidStep(cents);

export const lowerByStep = (cents: number) => cents - bidStep(cents - dollars(1));
