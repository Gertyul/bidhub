export const secondsLeft = (endsAt: number, now: number) => Math.max(0, Math.ceil((endsAt - now) / 1000));

const pad = (value: number) => String(value).padStart(2, '0');

const split = (totalSeconds: number) => ({
  hours: Math.floor(totalSeconds / 3600),
  minutes: Math.floor((totalSeconds % 3600) / 60),
  seconds: totalSeconds % 60,
});

export const formatClock = (totalSeconds: number) => {
  const { hours, minutes, seconds } = split(totalSeconds);
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(seconds)}` : `${pad(minutes)}:${pad(seconds)}`;
};

const plural = (value: number, unit: string) => `${value} ${unit}${value === 1 ? '' : 's'}`;

export const describeDuration = (totalSeconds: number) => {
  const { hours, minutes, seconds } = split(totalSeconds);
  const parts = [
    hours > 0 && plural(hours, 'hour'),
    minutes > 0 && plural(minutes, 'minute'),
    (seconds > 0 || totalSeconds === 0) && plural(seconds, 'second'),
  ];
  return parts.filter(Boolean).join(' ');
};

const daySeconds = 86_400;
const dayMs = daySeconds * 1000;

const splitDays = (totalSeconds: number) => ({
  days: Math.floor(totalSeconds / daySeconds),
  rest: totalSeconds % daySeconds,
});

export type WaitPart = { value: string; unit: 'd' | 'h' | 'm' | 's' };

export const splitWait = (totalSeconds: number): WaitPart[] => {
  const { days, rest } = splitDays(totalSeconds);
  const { hours, minutes, seconds } = split(rest);
  const parts: WaitPart[] = [
    { value: String(days), unit: 'd' },
    { value: String(hours), unit: 'h' },
    { value: pad(minutes), unit: 'm' },
    ...(days > 0 ? [] : [{ value: pad(seconds), unit: 's' } as const]),
  ];
  return parts.slice(days > 0 ? 0 : hours > 0 ? 1 : 2);
};

export const describeWait = (totalSeconds: number) => {
  const { days, rest } = splitDays(totalSeconds);
  if (days === 0) return describeDuration(rest);
  const { hours, minutes } = split(rest);
  return [plural(days, 'day'), hours > 0 && plural(hours, 'hour'), minutes > 0 && plural(minutes, 'minute')]
    .filter(Boolean)
    .join(' ');
};

const clockTime = new Intl.DateTimeFormat('en-US', { hour: 'numeric', minute: '2-digit' });
const shortDate = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' });

const fullTime = new Intl.DateTimeFormat('en-US', {
  weekday: 'short',
  month: 'short',
  day: 'numeric',
  hour: 'numeric',
  minute: '2-digit',
  timeZoneName: 'short',
});

export const formatFullTime = (time: number) => fullTime.format(time);

const dayNumber = (time: number) => {
  const date = new Date(time);
  return Math.round(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()) / dayMs);
};

export const formatStart = (startsAt: number, now: number) => {
  const daysAhead = dayNumber(startsAt) - dayNumber(now);
  const day = daysAhead === 0 ? 'Today' : daysAhead === 1 ? 'Tomorrow' : shortDate.format(startsAt);
  return `${day}, ${clockTime.format(startsAt).replace(/\s/g, '\u00a0')}`;
};
