# BidHub design system

BidHub is a dark saleroom. One object stands on a stage, and the light on that stage tells the bidder where they are: open, leading, outbid, last seconds, sold. Everything else stays quiet so that the object, the price and the time are read first.

There is one theme, dark. The components live in `web/src/shared/ui` and `web/src/entities/lot`, the tokens in `web/src/shared/styles/tokens.css`. To browse them, run `pnpm storybook` in `web`.

## Color

| Token | Value | Use | Contrast on `bg` |
| --- | --- | --- | --- |
| `bg` | `#07090a` | Page background, almost black and slightly cold | |
| `ink` | `#f3eee4` | Main text, selected controls | 17.3 |
| `soft` | `#bdc4c1` | Secondary text | 11.2 |
| `mute` | `#a3aba8` | Captions, bid times | 8.5 |
| `line` | `#ffffff1c` | Dividers | |
| `control` | `#ffffff12` | Background of fields and switches | |
| `panel`, `dialog` | `#14191a`, `#0e1213` | Lists and dialogs | |
| `signal` | `#ff5a36` | Live bidding only | 6.4 |
| `on-signal` | `#160603` | Text on `signal` | 6.4 on `signal` |
| `inverse` | `#0b0d0d` | Text on `ink` | |

- `signal` belongs to live bidding: placing a bid, "Live", "You lead", the time when a lot is about to close. Never use it for errors, links or ordinary buttons.
- Errors are a light plate, `ink` with `inverse` text. They are not red.
- State is never shown by color alone. There is always text next to it.
- Each lot has its own dark hue, which colors the background of its card.
- A color and a text size must not share a name, because Tailwind turns both into `text-*`. A test checks this.

## Type

| Font | Use | Weight |
| --- | --- | --- |
| Bodoni Moda | Headings, large prices, timers, lot numbers | 500 |
| Hanken Grotesk | Everything else | 400 and 600 |

- Use the `type-display` utility for Bodoni Moda. It turns off automatic optical sizing and sets `opsz` to 20. Without it the thin strokes disappear at large sizes, and "14" reads as "11".
- Use `type-figures` for amounts and times, so that digits have equal width.
- Headings use balanced wrapping.
- Body text is 16 px, small text is 13 to 15 px. Text inputs are at least 16 px, otherwise iPhones zoom the page.

## Size and spacing

| What | Value |
| --- | --- |
| Page margin | `clamp(16px, 3.4vw, 56px)`, content up to 1680 px |
| Buttons | 60, 56 and 44 px high |
| Touch targets | At least 44 px |
| Radius | 2 px for controls, 3 px for cards, 4 px for panels, 8 px for counts |
| Lot grid | 4 columns with a 12 px gap; 2 columns with an 8 px gap up to 900 px |
| Breakpoints | 601, 901, 1101 and 1301 px. Up to 900 px is the phone layout |
| Price in the room | `min(21.5vh, 14.2vw)`, on phones `min(12vh, 23vw)` |
| Timer in the room | `clamp(58px, 6.2vw, 96px)`, on phones 37 px |

## Stage light

`LotStage` draws the wall with the lot number, the object, its shadow, the floor with a reflection, and a dusty beam in one WebGL2 shader.

| Light | When | Look |
| --- | --- | --- |
| `idle` | The room is open and you have not bid | Warm spotlight from the left, cold green wall |
| `leading` | You lead | Brighter, wider spotlight and a golden wall |
| `outbid` | Someone is ahead of you | The spotlight is off, cold blue rim light, muted object |
| `final` | Last 30 seconds, you lead or have not bid | The red wall pulses once a second, narrow spotlight |
| `finalOutbid` | Last 30 seconds, you are outbid | The same without the spotlight |
| `sold` | Bidding is over | The house lights come on |
| `off` | Between lots | Darkness before the spotlight strikes |

- Lights blend into each other. A new bid adds a short flash, stronger for your own bid.
- The stage draws nothing while it is off screen or the tab is hidden. The pixel ratio is at most 1.5, and it drops when frames are slow. Leaving the page frees the WebGL context.
- On the first screen the lot number stands to the left of the object, which covers at most a third of the last digit. 1, 12 and 120 are all readable.
- Without WebGL2 the image is shown on a gradient whose color follows the light. The site does the same when WebGL runs on the processor instead of a graphics card.

## Lot images

| Kind | On the stage | On the card |
| --- | --- | --- |
| `cutout`, a transparent image, with or without a normal map | The object itself, lit from its surface. Without a map the relief comes from the outline, and a fill light keeps the object readable | The object over the lot hue and number |
| `photo`, any photo with its background | The whole photo as a lit panel with a shadow and a reflection | Shown whole over its own blurred copy. The number has its usual size and place but lies over the photo and brightens it, so it shows on dark and light areas |

- Photos are never stretched or cropped. `arrangeLots` gives tall photos tall tiles and wide photos wide tiles, and keeps the order of the lots.
- Text over a photo sits on a dark gradient strong enough for a white photo. Contrast is at least 4.5, and a test measures it on real pixels.
- If the photo is missing or does not load, the card and the stage say "No photo".

## Motion

The main curve is `ease-stage`, `cubic-bezier(0.2, 0.7, 0.1, 1)`.

| What | How |
| --- | --- |
| Price | Digits roll for 0.9 s, each changed digit starts 45 ms after the previous one |
| Timer | The new digit appears at once and settles within 0.11 s. It never rolls: halfway through, the time would be unreadable |
| Sending a bid | A line runs along the bottom of the button until the server answers |
| Dialog | Rises 30 px in 0.5 s |
| Toast | Slides in for 0.5 s and stays for 5 s, longer while it is hovered or focused |
| Lots on scroll | Rise 34 px in 1 s, neighbours 70 ms apart, the object 130 ms after its card |
| Headings and text on scroll | The same, but 16 px and 0.7 s |
| First screen | The text settles by 18 px without fading. The photo is there from the start, and the lamps warm up around it |
| Another lot on the first screen | The light goes out and the text leaves for 0.36 s, then the spotlight strikes the new object |
| From a card to the lot page | The photo flies to its place on the stage for 0.7 s, then the light comes on. |
| Another filter or page | The old lots fade to 25% in 0.14 s, the first 12 new ones rise for 0.52 s, 35 ms apart |
| Card under the pointer | A warm glow follows the pointer, the object lifts and brightens |
| Header | Leaves when the page scrolls down and returns as soon as it scrolls up or gets focus |

Use `revealLot` and `revealCalmly` from `web/src/shared/lib/reveal.ts` as a `ref`, and mark the object with `data-reveal-object`.

- An element is hidden only after the observer has reported that it is below the screen. If the observer never runs, everything stays visible.
- What is on the screen when the page opens is never hidden.
- Each element appears once. Scrolling back does not repeat it.
- An element starts when it is 8% of the screen above the lower edge. At the very edge the motion would be over before anyone sees it.
- The motion plays at any scrolling speed. When the page flies or jumps, elements start from 40% opacity instead of 0, so there are no empty places.
- Only `opacity` and `transform` change, so the layout does not move.

The home page ends with a slow row of categories and materials, each a link to the catalogue. It moves only while it is on the screen, and stops under the mouse, on focus and with its button. With `prefers-reduced-motion` the words stand still in several lines.

Motion explains a change. With `prefers-reduced-motion` all animations are off, and the stage draws a single frame per change.

## Accessibility

- The target is WCAG 2.2 AA. Every story is checked with axe in Chromium, Firefox and WebKit.
- Everything works from the keyboard, and focus is always visible.
- A button that cannot be used now has `aria-disabled`, not `disabled`, so it keeps focus after a bid.
- Rolling digits are hidden from screen readers. Next to them is plain text: "$48,500", "5 minutes 12 seconds left".
- The timer does not announce every second. In the room it announces only the last 30 seconds and an extension.
- Amount hints are announced as they appear. A typed amount is never erased, even if the price overtakes it.

## Writing

- The interface is in English, short and plain. Buttons say what happens: "Bid $48,750", not "Submit".
- A hint says how to fix the problem: "Minimum bid is $48,750".
- Time until the start has units: "5h 08m 10s", and "2d 5h 08m" when it is more than a day.
- Money reaches components in cents and is shown in dollars. Cents appear only when there are any.
