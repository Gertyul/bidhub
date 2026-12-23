import { expect, test } from '@playwright/test';
import { openStory, readStories } from './stories';

const desktop = { width: 1280, height: 800 };
const phone = { width: 390, height: 844 };
const stageSize = '.lot-stage { width: 640px !important; height: 400px !important; }';
const phoneStageSize = '.lot-stage { width: 390px !important; height: 400px !important; }';
const stagesInEveryBrowser = ['idle', 'white-photo', 'without-web-gl'];

const stories = readStories().filter(({ tags }) => tags.includes('screenshot'));
const stages = stories.filter(({ tags }) => tags.includes('stage'));
const components = stories.filter(({ tags }) => !tags.includes('stage'));

const shortName = (id: string) => id.replace(/^(shared-ui|entities-lot)-/, '');

test('the build has stories to compare', () => {
  expect(components.length).toBeGreaterThan(15);
  expect(stages.length).toBeGreaterThan(10);
});

for (const [device, size] of Object.entries({ desktop, phone })) {
  for (const { id } of components) {
    test(`${shortName(id)} on ${device}`, async ({ page }) => {
      await openStory(page, id, size);
      await expect(page).toHaveScreenshot(`${shortName(id)}-${device}.png`, { fullPage: true });
    });
  }
}

for (const { id } of stages) {
  const everywhere = stagesInEveryBrowser.some((name) => id.endsWith(`--${name}`));
  for (const [device, size] of Object.entries({ desktop, phone })) {
    if (device === 'phone' && !everywhere) continue;
    test(`${shortName(id)} on ${device}`, async ({ page, browserName }) => {
      test.skip(browserName !== 'chromium' && !everywhere, 'Every light is compared in Chromium');
      await openStory(page, id, size);
      await page.addStyleTag({ content: device === 'phone' ? phoneStageSize : stageSize });
      const stage = page.locator('.lot-stage');
      if (!id.endsWith('without-web-gl') && !id.endsWith('no-photo')) {
        await expect(stage.locator('canvas[data-drawn]')).toBeVisible();
      }
      await expect(stage).toHaveScreenshot(`${shortName(id)}-${device}.png`);
    });
  }
}
