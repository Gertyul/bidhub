import './reveal.css';

type Tone = { shift: number; durationMs: number };

const lotTone: Tone = { shift: 34, durationMs: 1000 };
const calmTone: Tone = { shift: 16, durationMs: 700 };

const easing = 'cubic-bezier(0.2, 0.7, 0.1, 1)';
const neighbourDelayMs = 70;
const longestDelayMs = 210;
const objectDelayMs = 130;
const arrivalLine = 0.92;
const fastStartOpacity = 0.4;
const fastPixelsPerMs = 2;
const fastScrollMs = 200;
const speedSampleMs = 50;

const tones = new WeakMap<Element, Tone>();
const waiting = new Set<HTMLElement>();
let observer: IntersectionObserver | undefined;
let lastScroll = { y: 0, at: 0 };
let fastUntil = 0;

const prefersStillness = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

const objectFrames = (object: Element, startOpacity: number): Keyframe[] =>
  object.getAttribute('data-reveal-object') === 'photo'
    ? [
        { opacity: startOpacity, transform: 'scale(1.06)' },
        { opacity: 1, transform: 'none' },
      ]
    : [
        { opacity: startOpacity, transform: 'translateY(26px)' },
        { opacity: 1, transform: 'none' },
      ];

const play = (element: HTMLElement, delay = 0) => {
  const { shift, durationMs } = tones.get(element) ?? lotTone;
  const startOpacity = performance.now() < fastUntil ? fastStartOpacity : 0;
  element.animate(
    [
      { opacity: startOpacity, transform: `translateY(${shift}px)` },
      { opacity: 1, transform: 'none' },
    ],
    { duration: durationMs, delay, easing, fill: 'backwards' },
  );
  for (const object of element.querySelectorAll('[data-reveal-object]')) {
    object.animate(objectFrames(object, startOpacity), {
      duration: durationMs,
      delay: delay + objectDelayMs,
      easing,
      fill: 'backwards',
    });
  }
};

const finish = (element: HTMLElement) => {
  observer?.unobserve(element);
  waiting.delete(element);
  element.removeAttribute('data-reveal');
  element.style.removeProperty('--reveal-shift');
};

const handleScroll = () => {
  const now = performance.now();
  const y = window.scrollY;
  const distance = Math.abs(y - lastScroll.y);
  const elapsed = now - lastScroll.at;
  const jumped = distance > window.innerHeight / 2;
  if (elapsed < speedSampleMs && !jumped) return;
  lastScroll = { y, at: now };
  if (waiting.size === 0 || (distance / elapsed < fastPixelsPerMs && !jumped)) return;
  fastUntil = now + fastScrollMs;
  [...waiting].filter((element) => element.getBoundingClientRect().bottom < 0).forEach(finish);
};

const handleFocus = ({ target }: FocusEvent) => {
  const element = target instanceof Element && target.closest<HTMLElement>('[data-reveal="waiting"]');
  if (!element) return;
  finish(element);
  play(element);
};

const handleEntries = (entries: IntersectionObserverEntry[]) => {
  const still = prefersStillness();
  const arrived: IntersectionObserverEntry[] = [];

  for (const entry of entries) {
    const element = entry.target as HTMLElement;
    const { top, bottom } = entry.boundingClientRect;
    if (still || bottom < 0) {
      finish(element);
    } else if (waiting.has(element)) {
      if (entry.isIntersecting) arrived.push(entry);
    } else if (top < window.innerHeight) {
      finish(element);
    } else {
      waiting.add(element);
      element.style.setProperty('--reveal-shift', `${tones.get(element)?.shift ?? lotTone.shift}px`);
      element.setAttribute('data-reveal', 'waiting');
    }
  }

  arrived
    .sort((a, b) => a.boundingClientRect.left - b.boundingClientRect.left)
    .forEach(({ target }, index) => {
      finish(target as HTMLElement);
      play(target as HTMLElement, Math.min(index * neighbourDelayMs, longestDelayMs));
    });
};

const revealWith = (tone: Tone) => (element: HTMLElement | null) => {
  if (!element || typeof IntersectionObserver !== 'function') return;
  if (!observer) {
    observer = new IntersectionObserver(handleEntries, {
      rootMargin: `0px 0px ${Math.round((arrivalLine - 1) * 100)}% 0px`,
    });
    lastScroll = { y: window.scrollY, at: performance.now() };
    window.addEventListener('scroll', handleScroll, { passive: true });
    document.addEventListener('focusin', handleFocus);
  }
  tones.set(element, tone);
  observer.observe(element);
  return () => finish(element);
};

export const revealLot = revealWith(lotTone);
export const revealCalmly = revealWith(calmTone);
