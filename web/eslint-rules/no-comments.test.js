import css from '@eslint/css';
import { RuleTester } from 'eslint';
import tseslint from 'typescript-eslint';
import { describe, it } from 'vitest';
import { noComments } from './no-comments.js';

RuleTester.describe = describe;
RuleTester.it = it;

const errors = [{ messageId: 'comment' }];

new RuleTester({
  languageOptions: { parser: tseslint.parser, parserOptions: { ecmaFeatures: { jsx: true } } },
}).run('no-comments in TSX', noComments, {
  valid: [
    "const url = 'https://bidhub.test';",
    "const url = '//evil.test';",
    'const text = `/* text */ // ${1}`;',
    'const pattern = /\\/\\*x\\*\\//;',
    'const link = <a href="//bidhub.test">// text</a>;',
  ],
  invalid: [
    { code: 'const a = 1; // note', errors },
    { code: '/* note */ const a = 1;', errors },
    { code: '/** note */\nconst a = 1;', errors },
    { code: '// @ts-expect-error\nconst a = 1;', errors },
    { code: 'const view = <p>{/* note */}</p>;', errors },
  ],
});

new RuleTester({ plugins: { css }, language: 'css/css', languageOptions: { tolerant: true } }).run(
  'no-comments in CSS',
  noComments,
  {
    valid: ['a::before { content: "/* text */"; }', 'a { background: url("//bidhub.test/a.png"); }'],
    invalid: [
      { code: '/* note */ a { color: red; }', errors },
      { code: 'a { color: /* note */ red; }', errors },
      { code: 'a /* note */ b { color: red; }', errors },
      { code: '@theme { --a: 1px; /* note */ }', errors },
    ],
  },
);
