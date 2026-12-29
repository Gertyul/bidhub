# 0008. Website

Date: 2026-12-29. Status: accepted.

## Delivery

**The site is a static build served by nginx.** nginx also passes `/api` to Api, so the browser sees one origin: no CORS, and the refresh cookie stays `SameSite`. The container runs as an ordinary user with a read-only file system. Api trusts the forwarded address only from the Docker networks.

**The content security policy allows only our own files.** Inline scripts and styles are blocked. Radix `Select` and `Dialog` add an inline `<style>`, so the site uses `NativeSelect`, which also opens the system list on phones.

**Text from sellers is rendered only as text.** React escapes it, `dangerouslySetInnerHTML` is not used, and a browser test tries to inject markup into a title, an attribute and a description.

## Data

**Types come from the API.** The API build writes `web/openapi.json`, and `pnpm api:types` turns it into TypeScript. ci fails when either file is out of date. Attribute filters have names like `attributes.year.from` that depend on the category, so they are the only parameters missing from the description.

**The address holds the whole state of the catalogue.** Search, category, filters, sorting and page are read from it and written back in one place, `catalogueState.ts`. Unknown categories, sorts and malformed numbers are dropped. An attribute that the server refuses is reported with a button that clears the filters. Typing in the search replaces the history entry, every other change adds one, so Back undoes one step at a time.

**Times follow the server clock.** The `Date` header gives the difference, and differences under two seconds are ignored.

## Speed

**The main photo does not wait for the application.** The 1 kB `early.ts` starts together with the main script, requests the data of the page and then its first photo. The application takes over the same response, so nothing is requested twice.

**Other photos wait until the page has loaded** or the visitor scrolls, touches or presses a key. Native lazy loading was not enough: Chrome loaded 14 photos ahead of the main one.

**Pages are not split into separate files.** All of them take about 10 kB, and one more round trip costs more than that. Only the stage is loaded separately.

**The stage needs a graphics card.** Drawn by the processor, one frame took about 160 ms in the Lighthouse phone profile and made the page unresponsive. The renderer name shows this case, and the visitor gets the photo, the number and a gradient instead.

## Checks

**Lighthouse runs in ci against the Docker build** for the home page, the catalogue and a lot page. Each page is measured three times in the phone profile and the median counts: at least 95 for performance, accessibility and best practices, and the main content within 2.5 seconds. Any console error fails the check. The same job runs the browser tests against nginx with its real security policy.

ci machines have no graphics card, so Lighthouse measures the version without the stage. The cost of the stage itself has to be measured on a real device.

## Consequences

- There is no server rendering. Search engines that do not run scripts see only the title and description of the site.
- `early.ts` and `nginx/default.conf` repeat the first request of each page. If they differ, the data is requested twice, and a browser test fails.
- Vite needs two configurations: `vite.config.ts` for development and Storybook, `vite.site.config.ts` for the build with the early script.
