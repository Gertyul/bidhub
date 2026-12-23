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
| Lot grid | 12 columns with a 12 px gap; 2 columns with an 8 px gap up to 900 px |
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
- Without WebGL2 the image is shown on a gradient whose color follows the light.

## Lot images

| Kind | On the stage | On the card |
| --- | --- | --- |
| `cutout`, a transparent image with a normal map | The object itself, lit from its surface | The object over the lot hue and number |
| `photo`, any photo with its background | The whole photo as a lit panel with a shadow and a reflection | Fills the card, cropped to the center, without the number |

- Photos are never stretched. Vertical, horizontal and square photos all work.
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
- Money reaches components in cents and is shown in dollars. Cents appear only when there are any.
