import { defineConfig, devices } from '@playwright/test';

const port = 6007;
const sitePort = 6008;
const siteUrl = process.env.SITE_URL ?? `http://localhost:${sitePort}`;
const siteTests = 'site/**/*.test.ts';
const storybook = { testIgnore: siteTests };
const site = { testMatch: siteTests };

const preview = (outDir: string, servedPort: number) => ({
  command: `pnpm exec vite preview --outDir ${outDir} --port ${servedPort} --strictPort --bypass-lock`,
  port: servedPort,
  reuseExistingServer: false,
});

export default defineConfig({
  testDir: 'tests',
  outputDir: 'test-results',
  snapshotPathTemplate: 'tests/screenshots/{projectName}/{arg}{ext}',
  fullyParallel: true,
  forbidOnly: Boolean(process.env.CI),
  workers: 4,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: `http://localhost:${port}`,
    contextOptions: { reducedMotion: 'reduce' },
  },
  projects: [
    { name: 'chromium', ...storybook, use: devices['Desktop Chrome'] },
    { name: 'site-chromium', ...site, use: { ...devices['Desktop Chrome'], baseURL: siteUrl } },
    { name: 'firefox', ...storybook, use: devices['Desktop Firefox'] },
    { name: 'site-firefox', ...site, use: { ...devices['Desktop Firefox'], baseURL: siteUrl } },
    { name: 'webkit', ...storybook, use: devices['Desktop Safari'] },
    {
      name: 'site-webkit',
      ...site,
      use: { ...devices['Desktop Safari'], deviceScaleFactor: 1, baseURL: siteUrl },
    },
  ],
  webServer: process.env.SITE_URL ? [] : [preview('storybook-static', port), preview('dist', sitePort)],
});
