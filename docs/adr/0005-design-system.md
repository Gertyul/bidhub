# 0005. Design system

Date: 2026-12-24. Status: accepted.

## Decisions

**Tokens are Tailwind theme variables.** The default colors, sizes and breakpoints are removed, so only values from `docs/DESIGN.md` can be used. Simple components use utilities. Buttons, cards, bid fields and the stage have CSS files, because their gradients and states are unreadable as class names.

**Radix UI for behavior, our own look.** It covers focus, keyboard and ARIA for Select, Checkbox, Switch, Dialog, Toast and Tabs.

**The bid step table exists in the browser as a hint.** The stepper needs it to move between amounts without a request. The server calculates the step again and has the last word.

**Bid state is a value, not hidden in the field.** `BidDraft` says whether the amount came from steps, a quick button or typing. An amount chosen by steps follows the price up. A typed one stays as it is and gets a hint.

**The image kind is explicit.** `cutout` and `photo` are different types, and only `cutout` requires a normal map. Guessing from transparency would need to read pixels in the browser.

**Digit width is a token.** All digits of the subset of Bodoni Moda we use are equally wide with `tabular-nums`, so there is no need to measure them in the browser.

**Tests run on stories.** Vitest runs every story in Chromium, Firefox and WebKit, with axe on each. Playwright compares screenshots and measures the contrast of text over photos, which axe cannot judge.

**Screenshots are made in the Playwright image used by CI.** `pnpm screenshots:update` reads the image from `ci.yml`, so there is one source for its version. Screenshots taken on Windows or macOS would differ in text rendering. Local runs use two browsers at a time and CI uses four: four WebKit instances nearly fill the 8 GB that Docker has on a developer machine, and have crashed a run.

**Every light is compared in Chromium only.** The other browsers compare three stages. The film grain compresses badly, and a full set would add many megabytes to the repository.

**Comments are found by an ESLint rule.** It reads comments from the parser for TypeScript and CSS, so `"//"` inside a string is not a problem. Inline ESLint directives are switched off, since they are comments too.

**npm audit fails on high and critical only.** NuGet fails on any severity. The npm tree is mostly build tools that never reach users, and a minor advisory there would stop every pull request. All advisories are still printed.

**TypeScript stays at 6.0.** `typescript-eslint` does not support 6.1 and later yet. Dependabot ignores newer minor and major versions until it does.

## Consequences

- Playwright is updated by hand: the packages, the image in `ci.yml` and the screenshots change together. The update script fails if the versions differ.
- There is no site entry point yet, so the CI build is a Storybook build. The site build is added with the first page.
- The axe rule `aria-hidden-focus` is off for the story with an open Select. Radix hides the page while the list is open and keeps focus inside it, which that story checks.
