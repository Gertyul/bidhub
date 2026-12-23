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
