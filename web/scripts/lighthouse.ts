import { chromium } from '@playwright/test';
import lighthouse from 'lighthouse';
import type { components } from '../src/shared/api/schema';

const site = process.env.SITE_URL ?? 'http://localhost:3000';
const port = 9333;
const runs = 3;
const lowestScore = 95;
const slowestPaintMs = 2500;
const categories = ['performance', 'accessibility', 'best-practices'];

const median = (values: number[]) => values.toSorted((a, b) => a - b)[Math.floor(values.length / 2)] ?? 0;

const findLot = async () => {
  const response = await fetch(`${site}/api/lots?sort=StartingSoon&pageSize=1`);
  const { items } = (await response.json()) as components['schemas']['LotCatalogue'];
  if (!items[0]) throw new Error('The site has no lots to measure.');
  return `/lots/${items[0].id}`;
};

const measure = async (path: string) => {
  const result = await lighthouse(`${site}${path}`, {
    port,
    onlyCategories: categories,
    logLevel: 'error',
  });
  if (!result || result.lhr.runtimeError) throw new Error(result?.lhr.runtimeError?.message ?? 'No result.');
  const { lhr } = result;
  const failed = Object.values(lhr.audits)
    .filter(({ score, scoreDisplayMode }) => score === 0 && scoreDisplayMode === 'binary')
    .map(({ id }) => id);
  return {
    scores: categories.map((name) => Math.round((lhr.categories[name]?.score ?? 0) * 100)),
    paintMs: lhr.audits['largest-contentful-paint']?.numericValue ?? Infinity,
    consoleErrors: lhr.audits['errors-in-console']?.score !== 1,
    failed,
  };
};

const pages = { home: '/', catalogue: '/lots', lot: await findLot() };
const browser = await chromium.launch({ args: [`--remote-debugging-port=${port}`] });
const problems: string[] = [];

try {
  for (const [name, path] of Object.entries(pages)) {
    const results: Awaited<ReturnType<typeof measure>>[] = [];
    for (let run = 0; run < runs; run += 1) results.push(await measure(path));
    const paintMs = Math.round(median(results.map((result) => result.paintMs)));
    const scores = categories.map((_, index) => median(results.map((result) => result.scores[index] ?? 0)));
    const failed = [...new Set(results.flatMap((result) => result.failed))];
    console.log(
      `${name}: ${categories.map((category, index) => `${category} ${scores[index]}`).join(', ')}, LCP ${paintMs} ms`,
    );
    if (failed.length > 0) console.log(`  failed audits: ${failed.join(', ')}`);
    if (scores.some((score) => score < lowestScore)) problems.push(`${name} scores below ${lowestScore}`);
    if (paintMs > slowestPaintMs) problems.push(`${name} paints later than ${slowestPaintMs} ms`);
    if (results.some((result) => result.consoleErrors)) problems.push(`${name} logs errors to the console`);
  }
} finally {
  await browser.close();
}

if (problems.length > 0) {
  console.error(problems.join('\n'));
  process.exitCode = 1;
}
