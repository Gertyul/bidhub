import { expect, test, type Page } from '@playwright/test';
import { makeLots, openCard, openHome, serve } from './server';

type Sample = { opacity: number; shift: number; shown: number };

const revealed = '.lot-card';
const wheelNotch = 120;

const recordCards = (page: Page) =>
  page.evaluate((selector) => {
    const samples: Sample[][] = [];
    const cards = Array.from(document.querySelectorAll(selector));
    const record = () => {
      cards.forEach((card, index) => {
        const { opacity, transform } = getComputedStyle(card);
        const box = card.getBoundingClientRect();
        const seen = Math.min(box.bottom, innerHeight) - Math.max(box.top, 0);
        (samples[index] ??= []).push({
          opacity: Number(opacity),
          shift: new DOMMatrixReadOnly(transform).m42,
          shown: Math.max(0, seen) / Math.min(box.height, innerHeight),
        });
      });
      requestAnimationFrame(record);
    };
    record();
    Object.assign(window, { cardSamples: samples });
  }, revealed);

const readSamples = (page: Page) =>
  page.evaluate(() => (window as unknown as { cardSamples: Sample[][] }).cardSamples);

const scrollToTheEnd = async (page: Page, pauseMs: number) => {
  await page.mouse.move(600, 400);
  const height = await page.evaluate(() => document.documentElement.scrollHeight);
  for (let y = 0; y < height; y += wheelNotch) {
    await page.mouse.wheel(0, wheelNotch);
    await page.waitForTimeout(pauseMs);
  }
  await expect
    .poll(() =>
      page.evaluate(() => window.scrollY + window.innerHeight >= document.documentElement.scrollHeight - 2),
    )
    .toBe(true);
};

const isMoving = ({ opacity, shift, shown }: Sample) =>
  shown > 0.1 && opacity > 0.02 && opacity < 0.9 && shift > 1;

test.describe('with motion', () => {
  test.use({ contextOptions: { reducedMotion: 'no-preference' } });

  test.beforeAll('draw everything once so that a cold browser does not freeze', async ({ browser }) => {
    const page = await browser.newPage({ reducedMotion: 'no-preference' });
    await openHome(page);
    await scrollToTheEnd(page, 30);
    await page.close();
  });

  for (const [speed, pauseMs] of Object.entries({ calm: 90, quick: 15 })) {
    test(`cards fade in and rise under a ${speed} wheel`, async ({ page }) => {
      await openHome(page);
      const cards = page.locator(revealed);
      await expect(cards).toHaveCount(14);
      await expect.poll(() => cards.last().evaluate((card) => getComputedStyle(card).opacity)).toBe('0');
      await recordCards(page);
      await scrollToTheEnd(page, pauseMs);
      await expect(page.locator('[data-reveal="waiting"]')).toHaveCount(0);

      const samples = await readSamples(page);
      const still = samples.flatMap((card, index) => (card.some(isMoving) ? [] : [index + 1]));
      expect(still, 'cards that appeared without visible motion').toEqual([]);
      await expect
        .poll(() => cards.evaluateAll((all) => all.map((card) => getComputedStyle(card).opacity)))
        .toEqual(Array.from({ length: 14 }, () => '1'));
    });
  }

  test('cards of the catalogue rise while scrolling', async ({ page }) => {
    await serve(page, makeLots(20));
    await page.goto('/lots');
    const cards = page.locator(revealed);
    await expect(cards).toHaveCount(20);
    await expect.poll(() => cards.last().evaluate((card) => getComputedStyle(card).opacity)).toBe('0');
    await expect.poll(() => cards.first().evaluate((card) => getComputedStyle(card).opacity)).toBe('1');
    await recordCards(page);
    await scrollToTheEnd(page, 30);
    await expect(page.locator('[data-reveal="waiting"]')).toHaveCount(0);
    const samples = await readSamples(page);
    expect(samples.slice(8).filter((card) => !card.some(isMoving))).toEqual([]);
  });

  test('the old lots fade while a filter loads', async ({ page }) => {
    await serve(page, makeLots(4));
    await page.goto('/lots');
    const grid = page.locator('.lot-grid');
    await expect(page.locator(revealed)).toHaveCount(4);
    const old = await grid.evaluateHandle((element) => element);
    const held = Promise.withResolvers<undefined>();
    await page.route('**/api/lots?*category=*', async (route) => {
      await held.promise;
      await route.fallback();
    });
    await page.getByRole('button', { name: /^Furniture/ }).click();
    await expect(grid).toHaveCSS('opacity', '0.25');
    expect(await old.evaluate((element) => element.isConnected)).toBe(true);
    held.resolve(undefined);
    await expect(page.locator(revealed)).toHaveCount(1);
    await expect(grid).toHaveCSS('opacity', '1');
  });

  test('the photo flies from the card to the lot page', async ({ page }) => {
    await serve(page, makeLots(4));
    await page.goto('/lots');
    test.skip(!(await page.evaluate(() => 'startViewTransition' in document)));
    await page.evaluate(() => {
      const flights = new Set<string>();
      Object.assign(window, { flights });
      const record = () => {
        document.getAnimations().forEach(({ effect }) => {
          const target = (effect as KeyframeEffect | null)?.pseudoElement;
          if (target?.includes('lot-photo')) flights.add(target);
        });
        requestAnimationFrame(record);
      };
      record();
    });
    await openCard(page, 'Test lot 2');
    await expect(page).toHaveURL(/lot-2$/);
    await expect
      .poll(() => page.evaluate(() => [...(window as unknown as { flights: Set<string> }).flights]))
      .toContain('::view-transition-group(lot-photo-lot-2)');
  });

  test('the row of words moves, stops and shows the focused word', async ({ page }) => {
    await openHome(page);
    const row = page.getByRole('navigation', { name: 'Browse by category or material' });
    const track = row.locator('.browse-words__track');
    const readShift = () =>
      track.evaluate((element) => new DOMMatrixReadOnly(getComputedStyle(element).transform).m41);
    await page.waitForTimeout(300);
    expect(await readShift()).toBe(0);
    await row.scrollIntoViewIfNeeded();
    await page.mouse.move(0, 0);
    const start = await readShift();
    await expect.poll(readShift).toBeLessThan(start - 10);

    await row.getByRole('button', { name: 'Stop the moving words' }).click();
    await page.waitForTimeout(100);
    const stopped = await readShift();
    await page.waitForTimeout(300);
    expect(await readShift()).toBe(stopped);

    const last = row.getByRole('link').last();
    await last.focus();
    await expect(last).toBeInViewport({ ratio: 0.99 });
  });

  test('what the first screen shows is never hidden', async ({ page }) => {
    await openHome(page);
    const opacities = await page
      .locator('.hero__copy > *')
      .evaluateAll((parts) => parts.map((part) => getComputedStyle(part).opacity));
    expect(opacities).toEqual(opacities.map(() => '1'));
  });
});

test('with reduced motion every card is visible at once', async ({ page }) => {
  await openHome(page);
  await recordCards(page);
  await scrollToTheEnd(page, 15);
  const samples = (await readSamples(page)).flat();
  expect(samples.every(({ opacity, shift }) => opacity === 1 && shift === 0)).toBe(true);
});

test('with reduced motion the words stand still and all are visible', async ({ page }) => {
  await openHome(page);
  const row = page.getByRole('navigation', { name: 'Browse by category or material' });
  expect(await row.evaluate((element) => element.getAnimations({ subtree: true }).length)).toBe(0);
  await row.scrollIntoViewIfNeeded();
  await expect(row.getByRole('button')).toHaveCount(0);
  for (const link of await row.getByRole('link').all()) await expect(link).toBeInViewport({ ratio: 1 });
});
