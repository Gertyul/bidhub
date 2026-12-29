import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { arrivedAt, fetchOnce, startFirstRequest } from './firstRequest';

const site = 'http://localhost:3000';
const answers = vi.fn<typeof fetch>();

beforeEach(() => {
  vi.stubGlobal('window', { location: { origin: site } });
  vi.stubGlobal('fetch', answers.mockReset());
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.useRealTimers();
});

it('hands the early answer over exactly once and remembers when it came', async () => {
  vi.useFakeTimers({ now: 1_000 });
  answers.mockImplementation(() => Promise.resolve(new Response('early')));
  await expect((await startFirstRequest('/api/lots')).text()).resolves.toBe('early');
  vi.setSystemTime(9_000);

  await fetchOnce(new Request(`${site}/api/categories`));
  const first = await fetchOnce(new Request(`${site}/api/lots`));
  expect(arrivedAt(first)).toBe(1_000);
  await expect(first.text()).resolves.toBe('early');
  expect(answers).toHaveBeenCalledTimes(2);

  const second = await fetchOnce(new Request(`${site}/api/lots`));
  expect(arrivedAt(second)).toBe(9_000);
  expect(answers).toHaveBeenCalledTimes(3);
});

it('asks again when the early request failed', async () => {
  answers.mockRejectedValueOnce(new TypeError('offline')).mockResolvedValueOnce(new Response('late'));
  await expect(startFirstRequest('/api/lots')).rejects.toThrow('offline');
  const response = await fetchOnce(new Request(`${site}/api/lots`));
  await expect(response.text()).resolves.toBe('late');
});
