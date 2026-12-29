import { expect, test, type Locator, type Page } from '@playwright/test';
import { openStory } from './stories';

const minimumContrast = 4.5;

const textSelector = [
  '.lot-card__lot > span',
  '.lot-card__title button',
  '.lot-card__price',
  '.lot-card__line > :last-child',
  '.lot-card__description',
  '.lot-card__more > span',
].join(', ');

const hiddenText = `
  .lot-card__lot > span, .lot-card__info * { color: transparent !important; }
  .lot-card__info .button { opacity: 0; }
`;

const findShownTexts = (card: Locator) =>
  card.evaluate((element, selector) => {
    const cardBox = element.getBoundingClientRect();
    return Array.from(element.querySelectorAll(selector)).flatMap((text) => {
      const box = text.getBoundingClientRect();
      const shown = box.width > 0 && getComputedStyle(text.parentElement ?? text).opacity === '1';
      if (!shown) return [];
      return {
        label: text.textContent,
        color: getComputedStyle(text).color,
        x: box.x - cardBox.x,
        y: box.y - cardBox.y,
        width: box.width,
        height: box.height,
      };
    });
  }, textSelector);

type ShownText = Awaited<ReturnType<typeof findShownTexts>>[number];

const photographWithoutText = async (page: Page, card: Locator) => {
  const clip = await card.boundingBox();
  if (!clip) throw new Error('The card is not on the page.');
  return (await page.screenshot({ clip, style: hiddenText })).toString('base64');
};

const measureContrast = (page: Page, picture: string, texts: ShownText[]) =>
  page.evaluate(
    async ({ source, shownTexts }) => {
      const image = new Image();
      image.src = `data:image/png;base64,${source}`;
      await image.decode();
      const canvas = document.createElement('canvas');
      canvas.width = image.width;
      canvas.height = image.height;
      const context = canvas.getContext('2d', { willReadFrequently: true });
      if (!context) throw new Error('A 2D canvas is not available.');
      const luminance = (red: number, green: number, blue: number) => {
        const [r = 0, g = 0, b = 0] = [red, green, blue].map((channel) => {
          const value = channel / 255;
          return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
        });
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
      };
      return shownTexts.map(({ label, color, x, y, width, height }) => {
        context.fillStyle = color;
        context.fillRect(0, 0, 1, 1);
        const [red = 0, green = 0, blue = 0] = context.getImageData(0, 0, 1, 1).data;
        const foreground = luminance(red, green, blue);
        context.drawImage(image, 0, 0);
        const left = Math.floor(x * devicePixelRatio);
        const top = Math.floor(y * devicePixelRatio);
        const { data } = context.getImageData(
          left,
          top,
          Math.ceil((x + width) * devicePixelRatio) - left,
          Math.ceil((y + height) * devicePixelRatio) - top,
        );
        let contrast = Infinity;
        for (let index = 0; index < data.length; index += 4) {
          const background = luminance(data[index] ?? 0, data[index + 1] ?? 0, data[index + 2] ?? 0);
          const light = Math.max(foreground, background);
          const dark = Math.min(foreground, background);
          contrast = Math.min(contrast, (light + 0.05) / (dark + 0.05));
        }
        return { label, contrast };
      });
    },
    { source: picture, shownTexts: texts },
  );

const cardCount = 7;

for (const [device, size] of Object.entries({
  desktop: { width: 1280, height: 1600 },
  phone: { width: 390, height: 2400 },
})) {
  for (const state of ['resting', 'hovered']) {
    for (let index = 0; index < cardCount; index += 1) {
      test(`text over photo ${index + 1} is readable on ${device}, ${state}`, async ({ page }) => {
        await openStory(page, 'entities-lot-lotcard--photos', size);
        const cards = page.locator('.lot-card');
        await expect(cards).toHaveCount(cardCount);
        const card = cards.nth(index);
        if (state === 'hovered') await card.hover({ position: { x: 20, y: 20 } });
        const texts = await findShownTexts(card);
        expect(texts.length).toBeGreaterThanOrEqual(3);
        const picture = await photographWithoutText(page, card);
        const measured = await measureContrast(page, picture, texts);
        const failures = measured
          .filter(({ contrast }) => contrast < minimumContrast)
          .map(({ label, contrast }) => `${label}: ${contrast.toFixed(2)}`);
        expect(failures).toEqual([]);
      });
    }
  }
}
