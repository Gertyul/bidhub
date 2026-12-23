import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const read = (path: string) => readFileSync(new URL(path, import.meta.url), 'utf8');
const { packageManager, devDependencies } = JSON.parse(read('../package.json')) as {
  packageManager: string;
  devDependencies: { playwright: string };
};
const workflow = read('../../.github/workflows/ci.yml');
const image = /mcr\.microsoft\.com\/playwright:\S+/.exec(workflow)?.[0];

if (!image?.includes(`:v${devDependencies.playwright}-`)) {
  throw new Error(
    `ci.yml must use the image for Playwright ${devDependencies.playwright}, found ${image ?? 'none'}.`,
  );
}

const command = [
  `npm install --global --silent ${packageManager}`,
  'pnpm install --frozen-lockfile --store-dir /pnpm-store',
  process.argv.slice(2).join(' '),
].join(' && ');

const { status } = spawnSync(
  'docker',
  [
    'run',
    '--rm',
    '--init',
    '--ipc=host',
    '--volume',
    `${fileURLToPath(new URL('..', import.meta.url))}:/web`,
    '--volume',
    'bidhub-web-node-modules:/web/node_modules',
    '--volume',
    'bidhub-pnpm-store:/pnpm-store',
    '--workdir',
    '/web',
    '--env',
    'CI=true',
    image,
    'bash',
    '-c',
    command,
  ],
  { stdio: 'inherit' },
);

process.exit(status ?? 1);
