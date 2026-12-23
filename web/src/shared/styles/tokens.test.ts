import { readFileSync } from 'node:fs';
import { expect, it } from 'vitest';

const tokens = readFileSync(new URL('./tokens.css', import.meta.url), 'utf8');
const names = (group: string) =>
  Array.from(tokens.matchAll(new RegExp(`--${group}-([\\w-]+):`, 'g')), ([, name]) => name);

it('never gives a color and a text size the same name, because both become text-*', () => {
  const colors = names('color');
  expect(colors).toContain('ink');
  expect(names('text').filter((name) => colors.includes(name))).toEqual([]);
});
