const wholeDollars = new Intl.NumberFormat('en-US', {
  style: 'currency',
  currency: 'USD',
  maximumFractionDigits: 0,
});
const dollarsAndCents = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });
const groupedDigits = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 });

export const formatMoney = (cents: number) =>
  (cents % 100 === 0 ? wholeDollars : dollarsAndCents).format(cents / 100);

export const formatDollarAmount = (cents: number) => groupedDigits.format(cents / 100);
