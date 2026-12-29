import { readdirSync, readFileSync } from 'node:fs';
import { gzipSync } from 'node:zlib';

const dist = new URL('../dist/', import.meta.url);
const limitsKb = { js: 150, css: 20, lazy: 15 };

const page = readFileSync(new URL('index.html', dist), 'utf8');
const totals = { js: 0, css: 0, lazy: 0 };

for (const file of readdirSync(new URL('assets/', dist))) {
  const type = file.endsWith('.js') ? 'js' : file.endsWith('.css') ? 'css' : undefined;
  if (!type) continue;
  const sizeKb = gzipSync(readFileSync(new URL(`assets/${file}`, dist))).length / 1000;
  totals[page.includes(file) ? type : 'lazy'] += sizeKb;
}

const tooLarge = Object.entries(totals).filter(([name, size]) => {
  const limit = limitsKb[name as keyof typeof limitsKb];
  console.log(`${name}: ${size.toFixed(1)} kB of ${limit} kB`);
  return size > limit;
});

if (totals.js === 0 || tooLarge.length > 0) {
  console.error('The site is larger than allowed, or its scripts were not found.');
  process.exitCode = 1;
}
