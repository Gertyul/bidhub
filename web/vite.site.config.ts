import { fileURLToPath } from 'node:url';
import { defineConfig, mergeConfig, type Plugin } from 'vite';
import base from './vite.config.ts';

const early = 'early';

const loadEarlyScriptFirst: Plugin = {
  name: 'load-early-script-first',
  transformIndexHtml: {
    order: 'post',
    handler: (_, { bundle }) => {
      const chunk = Object.values(bundle ?? {}).find((file) => file.type === 'chunk' && file.name === early);
      if (!chunk) throw new Error('The early script is missing from the build.');
      return [
        {
          tag: 'script',
          attrs: { type: 'module', async: true, src: `/${chunk.fileName}` },
          injectTo: 'head-prepend',
        },
      ];
    },
  },
};

const fromHere = (path: string) => fileURLToPath(new URL(path, import.meta.url));

export default mergeConfig(
  base,
  defineConfig({
    plugins: [loadEarlyScriptFirst],
    build: {
      rolldownOptions: { input: { index: fromHere('index.html'), [early]: fromHere('src/early.ts') } },
    },
  }),
);
