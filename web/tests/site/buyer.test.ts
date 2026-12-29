import { expect, test, type Page } from '@playwright/test';
import { makeLots, openCard, serve } from './server';

const heading = (page: Page, name: string) => page.getByRole('heading', { level: 1, name, exact: true });
const cards = (page: Page) => page.locator('article.lot-card');
const count = (page: Page, text: string) =>
  expect(page.getByRole('status').filter({ hasText: /^[\d,]+ lots?$/ })).toHaveText(text);

test('a visitor finds a lot and comes back to the same results', async ({ page }) => {
  await serve(page, makeLots(20), { description: 'Made for a small dining room.' });
  await page.goto('/');
  await page.getByRole('link', { name: 'View the lot' }).click();
  await expect(heading(page, 'Test lot 1')).toBeVisible();
  await expect(page).toHaveTitle('Test lot 1 | BidHub');

  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Catalogue' }).click();
  await count(page, '20 lots');

  await page.getByRole('button', { name: /^Furniture/ }).click();
  await expect(page).toHaveURL(/\?category=furniture$/);
  await count(page, '5 lots');

  await page.getByRole('button', { name: 'Filters', exact: true }).click();
  await page.getByLabel('Type').selectOption('Chair');
  await count(page, '3 lots');
  await page.getByLabel('Starting price, to').fill('1,000');
  await page.getByLabel('Starting price, to').press('Enter');
  await count(page, '2 lots');
  await page.getByLabel('Sort by').selectOption('Highest price');
  await expect(cards(page).first()).toContainText('Test lot 9');
  await expect(page).toHaveURL(
    '/lots?category=furniture&sort=price-desc&maxPrice=1000&attributes.type=Chair',
  );

  await openCard(page, 'Test lot 9');
  await expect(heading(page, 'Test lot 9')).toBeVisible();
  await expect(page.getByText('Made for a small dining room.')).toBeVisible();
  await expect(page.getByText('Walnut', { exact: true })).toBeVisible();

  await page.goBack();
  await count(page, '2 lots');
  await expect(page.getByLabel('Sort by')).toHaveValue('price-desc');
  await expect(page.getByLabel('Type')).toHaveValue('Chair');
  await page.goBack();
  await expect(cards(page).first()).toContainText('Test lot 1');
  await page.goBack();
  await count(page, '3 lots');
  await expect(page.getByLabel('Starting price, to')).toHaveValue('');
  await page.reload();
  await count(page, '3 lots');
});

test('search follows typing and stays in the address', async ({ page }) => {
  await serve(page, makeLots(20));
  await page.goto('/');
  await page.getByRole('link', { name: 'Search lots' }).click();
  const search = page.getByRole('searchbox', { name: 'Search lots' });
  await expect(search).toBeFocused();
  await search.pressSequentially('lot 12');
  await count(page, '1 lot');
  await expect(page).toHaveURL(/\/lots\?search=lot\+12$/);
  await expect(search).toBeFocused();
  await expect(search).toHaveValue('lot 12');
  await search.fill('changed my mind');
  await page.getByRole('button', { name: 'Clear search and filters' }).click();
  await count(page, '20 lots');
  await search.fill('nothing like this');
  await expect(page.getByText('Nothing matches that')).toBeVisible();
  await page.getByRole('button', { name: 'Clear search and filters' }).click();
  await count(page, '20 lots');
  await expect(search).toHaveValue('');
  await page.goBack();
  await expect(page.getByText('Nothing matches that')).toBeVisible();
});

test('pages are links and a missing page leads to the first one', async ({ page }) => {
  await serve(page, makeLots(30));
  await page.goto('/lots');
  await expect(cards(page)).toHaveCount(24);
  await page.getByRole('link', { name: 'Page 2' }).click();
  await expect(cards(page)).toHaveCount(6);
  await expect(page).toHaveURL('/lots?page=2');
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
  await page.goto('/lots?page=9');
  await page.getByRole('button', { name: 'Go to the first page' }).click();
  await expect(cards(page)).toHaveCount(24);
});

test('text from sellers is never treated as markup', async ({ page }) => {
  const attack = '<img src=x onerror="window.hacked=true"><script>window.hacked=true</script>';
  const lots = makeLots(3).map((lot) => ({ ...lot, title: attack, attributes: { material: attack } }));
  await serve(page, lots, { description: `${attack}\nSecond line` });
  for (const path of ['/', '/lots', '/lots/lot-1']) {
    await page.goto(path);
    await expect(page.getByText(attack).first()).toBeVisible();
    await expect(page.locator('img[src="x"]')).toHaveCount(0);
  }
  await expect(page.getByText('Second line')).toBeVisible();
  expect(await page.evaluate(() => 'hacked' in window)).toBe(false);
});

test('the photos of a lot can be changed from the keyboard', async ({ page }) => {
  await serve(page, makeLots(4), { photos: 3 });
  await page.goto('/lots/lot-1');
  const second = page.getByRole('button', { name: 'Photo 2 of 3' });
  await second.focus();
  await page.keyboard.press('Enter');
  await expect(second).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('img', { name: 'Test lot 1, photo 2' })).toBeAttached();
});

test('a lot whose time has come does not promise bidding', async ({ page }) => {
  const [lot] = makeLots(1);
  if (!lot) throw new Error('There is no lot.');
  await serve(page, [{ ...lot, startsAt: new Date(Date.now() - 60_000).toISOString() }]);
  await page.goto('/lots/lot-1');
  await expect(page.getByText('bidding has not opened yet')).toBeVisible();
  await expect(page.getByRole('button')).toHaveCount(0);
});

test('the keyboard reaches everything on the way to a lot', async ({ page, browserName }) => {
  test.skip(browserName === 'webkit' && process.platform === 'win32', 'WebKit for Windows skips links');
  const tab = browserName === 'webkit' && process.platform === 'darwin' ? 'Alt+Tab' : 'Tab';
  await serve(page, makeLots(4));
  await page.goto('/lots');
  await expect(cards(page)).toHaveCount(4);
  await page.keyboard.press(tab);
  await expect(page.getByRole('link', { name: 'Skip to content' })).toBeFocused();
  await page.keyboard.press('Enter');
  await page.keyboard.press(tab);
  await expect(page.getByRole('searchbox', { name: 'Search lots' })).toBeFocused();
  const first = page.getByRole('link', { name: 'Test lot 1' });
  for (let presses = 0; presses < 20; presses += 1) {
    if (await first.evaluate((link) => link === document.activeElement)) break;
    await page.keyboard.press(tab);
  }
  await expect(first).toBeFocused();
  expect(await cards(page).evaluateAll((all) => all.map((card) => card.scrollTop))).toEqual([0, 0, 0, 0]);
  await page.keyboard.press('Enter');
  await expect(heading(page, 'Test lot 1')).toBeVisible();
  await expect(page.locator('main')).toBeFocused();
});

test('the words at the end of the home page lead to matching lots', async ({ page }) => {
  await serve(page, makeLots(4));
  await page.goto('/');
  const row = page.getByRole('navigation', { name: 'Browse by category or material' });
  await expect(row.getByRole('link')).toHaveText([/.+/, /.+/, /.+/, /.+/]);
  await expect(row.getByRole('link', { name: 'Walnut' })).toHaveAttribute('href', '/lots?search=Walnut');
  await row.getByRole('link', { name: 'Lighting' }).focus();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\?category=lighting$/);
  await count(page, '2 lots');
});

test('every state of the catalogue explains itself', async ({ page, context }) => {
  let status = 503;
  await serve(page, []);
  await page.route('**/api/lots?*', (route) =>
    status === 200 ? route.fallback() : route.fulfill({ status, json: {} }),
  );
  status = 400;
  await page.goto('/lots?search=chair');
  await expect(page.getByText('These filters do not work')).toBeVisible();
  status = 200;
  await page.getByRole('button', { name: 'Clear search and filters' }).click();
  await expect(page.getByText('The next sale is being prepared')).toBeVisible();
  await context.setOffline(true);
  await expect(page.getByText('You are offline. Times and prices')).toBeVisible();
  await context.setOffline(false);
  await expect(page.getByText('You are offline. Times and prices')).toBeHidden();
});

test('a server failure offers another try', async ({ page }) => {
  let broken = true;
  await serve(page, makeLots(3));
  await page.route('**/api/lots**', (route) =>
    broken ? route.fulfill({ status: 503, json: {} }) : route.fallback(),
  );
  await page.goto('/lots');
  const retry = page.getByRole('button', { name: 'Try again' });
  await expect(retry).toBeVisible({ timeout: 15_000 });
  broken = false;
  await retry.click();
  await expect(cards(page)).toHaveCount(3);
});

test('lots stay on the page when a refresh fails', async ({ page }) => {
  await page.clock.install();
  let broken = false;
  let failures = 0;
  await serve(page, makeLots(3));
  await page.route('**/api/lots?*', (route) => {
    if (!broken) return route.fallback();
    failures += 1;
    return route.fulfill({ status: 503, json: {} });
  });
  await page.goto('/lots');
  await expect(cards(page)).toHaveCount(3);
  broken = true;
  await expect
    .poll(
      async () => {
        await page.clock.runFor(60_000);
        return failures;
      },
      { timeout: 20_000 },
    )
    .toBe(4);
  await page.clock.runFor(1_000);
  await expect(cards(page)).toHaveCount(3);
  await count(page, '3 lots');
});

test('unknown lots and pages say so', async ({ page }) => {
  await serve(page, makeLots(2));
  await page.goto('/lots/lot-77');
  await expect(heading(page, 'This lot is not here')).toBeVisible();
  await page.goto('/no/such/page');
  await expect(page).toHaveTitle('Page not found | BidHub');
});

for (const width of [360, 768, 1440]) {
  test(`nothing sticks out at ${width}px`, async ({ page }) => {
    await page.setViewportSize({ width, height: 740 });
    await serve(page, makeLots(20), { photos: 8, description: 'word'.repeat(100) });
    for (const path of ['/', '/lots?category=furniture&minPrice=1', '/lots/lot-1', '/nowhere']) {
      await page.goto(path);
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
      const extra = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
      expect(extra, path).toBeLessThanOrEqual(0);
    }
    if (width === 360) {
      await page.goto('/');
      const action = await page.getByRole('link', { name: 'View the lot' }).boundingBox();
      expect(action && action.y + action.height).toBeLessThan(740);
    }
  });
}

const mainList = '/api/lots?sort=StartingSoon&pageSize=20';
const requestsOf = {
  '/': [mainList],
  '/lots': ['/api/lots?sort=StartingSoon&pageSize=24&page=1'],
  '/lots/lot-1': ['/api/lots/lot-1', mainList],
};

for (const [path, expected] of Object.entries(requestsOf)) {
  test(`the early request of ${path} is used by the page`, async ({ page }) => {
    await serve(page, makeLots(4));
    const requests: string[] = [];
    page.on('request', (request) => {
      const { pathname, search } = new URL(request.url());
      if (pathname.startsWith('/api/lots')) requests.push(pathname + search);
    });
    await page.goto(path);
    await expect(heading(page, path === '/lots' ? 'The catalogue' : 'Test lot 1')).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(requests).toEqual(expected);
  });
}
