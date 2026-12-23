import { readFileSync } from 'node:fs';
import { expect, type Page } from '@playwright/test';

type StoryEntry = { id: string; tags: string[] };

const indexFile = new URL('../storybook-static/index.json', import.meta.url);

export const readStories = () =>
  Object.values(
    (JSON.parse(readFileSync(indexFile, 'utf8')) as { entries: Record<string, StoryEntry> }).entries,
  );

export const openStory = async (page: Page, id: string, size: { width: number; height: number }) => {
  await page.setViewportSize(size);
  await page.clock.setFixedTime(new Date('2026-12-24T12:00:00Z'));
  await page.goto(`/iframe.html?id=${id}&viewMode=story`);
  await expect(page.locator('#storybook-root > *').first()).toBeAttached();
  await page.waitForLoadState('networkidle');
  await page.evaluate(async () => {
    await document.fonts.ready;
    await Promise.all(Array.from(document.images, (image) => image.decode().catch(() => undefined)));
  });
};
