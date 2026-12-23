import { expect, test, type Locator, type Page } from '@playwright/test';
import { openStory } from './stories';

const minimumContrast = 4.5;

const lowestContrast = async (page: Page, text: Locator) => {
  const box = await text.boundingBox();
  if (!box) throw new Error('The text is not on the page.');
  const color = await text.evaluate((element) => getComputedStyle(element).color);
  const hidden = await page.addStyleTag({
    content: '.lot-card__info * { color: transparent !important; } .lot-card__info .button { opacity: 0; }',
  });
  const picture = (await page.screenshot({ clip: box })).toString('base64');
  await hidden.evaluate((element) => element.parentNode?.removeChild(element));
  return page.evaluate(
    async ({ source, textColor }) => {
      const image = new Image();
      image.src = `data:image/png;base64,${source}`;
      await image.decode();
      const canvas = document.createElement('canvas');
      canvas.width = image.width;
      canvas.height = image.height;
      const context = canvas.getContext('2d');
      if (!context) throw new Error('A 2D canvas is not available.');
      const luminance = (red: number, green: number, blue: number) => {
        const [r = 0, g = 0, b = 0] = [red, green, blue].map((channel) => {
          const value = channel / 255;
          return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
        });
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
      };
      context.fillStyle = textColor;
      context.fillRect(0, 0, 1, 1);
      const [red = 0, green = 0, blue = 0] = context.getImageData(0, 0, 1, 1).data;
      const foreground = luminance(red, green, blue);
      context.drawImage(image, 0, 0);
      const { data } = context.getImageData(0, 0, canvas.width, canvas.height);
      let lowest = Infinity;
      for (let index = 0; index < data.length; index += 4) {
        const background = luminance(data[index] ?? 0, data[index + 1] ?? 0, data[index + 2] ?? 0);
        const [light, dark] = foreground > background ? [foreground, background] : [background, foreground];
        lowest = Math.min(lowest, (light + 0.05) / (dark + 0.05));
      }
      return lowest;
    },
    { source: picture, textColor: color },
  );
};

const textSelector = [
  '.lot-card__title button',
  '.lot-card__price',
  '.lot-card__line > :last-child',
  '.lot-card__description',
  '.lot-card__more > span',
].join(', ');

for (const [device, size] of Object.entries({
  desktop: { width: 1280, height: 1600 },
  phone: { width: 390, height: 2400 },
})) {
  for (const state of ['resting', 'hovered']) {
    test(`text over photos is readable on ${device}, ${state}`, async ({ page }) => {
      await openStory(page, 'entities-lot-lotcard--photos', size);
      const cards = page.locator('.lot-card');
      await expect(cards).toHaveCount(7);
      const failures: string[] = [];
      let checked = 0;
      for (const card of await cards.all()) {
        if (state === 'hovered') await card.hover({ position: { x: 20, y: 20 } });
        for (const text of await card.locator(textSelector).all()) {
          const shown = await text.evaluate((element) => {
            const box = element.getBoundingClientRect();
            return box.width > 0 && getComputedStyle(element.parentElement ?? element).opacity === '1';
          });
          if (!shown) continue;
          checked += 1;
          const contrast = await lowestContrast(page, text);
          if (contrast < minimumContrast) {
            failures.push(`${await text.textContent()}: ${contrast.toFixed(2)}`);
          }
        }
      }
      expect(checked).toBeGreaterThanOrEqual(21);
      expect(failures).toEqual([]);
    });
  }
}
