import { useRef, useState, type CSSProperties, type FocusEvent } from 'react';
import { Link } from 'react-router';
import type { LotList } from '@/entities/lot/queries';
import type { UpcomingLot } from '@/entities/lot/upcoming';
import { Icon } from '@/shared/ui/Icon';
import './BrowseWords.css';
import { listBrowseWords, type BrowseWord } from './wordList';

type BrowseWordsProps = { counts: LotList['categories']; lots: UpcomingLot[] };

const secondsPerWord = 4;

const WordList = ({ words, copy = false }: { words: BrowseWord[]; copy?: boolean }) => (
  <ul className="browse-words__list type-display" aria-hidden={copy || undefined} inert={copy}>
    {words.map(({ text, href }) => (
      <li key={text}>
        <Link to={href}>{text}</Link>
      </li>
    ))}
  </ul>
);

const watchVisibility = (onChange: (visible: boolean) => void) => (element: HTMLElement | null) => {
  if (!element) return;
  const observer = new IntersectionObserver((entries) => onChange(entries.at(-1)?.isIntersecting ?? false));
  observer.observe(element);
  return () => observer.disconnect();
};

export function BrowseWords({ counts, lots }: BrowseWordsProps) {
  const [paused, setPaused] = useState(false);
  const [visible, setVisible] = useState(false);
  const [watch] = useState(() => watchVisibility(setVisible));
  const track = useRef<HTMLDivElement>(null);
  const words = listBrowseWords(counts, lots);
  if (words.length === 0) return null;

  const bringIntoView = ({ target }: FocusEvent<HTMLElement>) => {
    const [movement] = track.current?.getAnimations() ?? [];
    const list = target.closest('ul');
    const { left, right } = target.getBoundingClientRect();
    if (!movement || !list || (left >= 0 && right <= window.innerWidth)) return;
    const start = target.getBoundingClientRect().left - list.getBoundingClientRect().left;
    const duration = Number(movement.effect?.getComputedTiming().duration);
    movement.currentTime = (start / list.offsetWidth) * duration;
  };

  return (
    <nav
      ref={watch}
      aria-label="Browse by category or material"
      className="browse-words"
      data-visible={visible || undefined}
      data-paused={paused || undefined}
      style={{ '--duration': `${words.length * secondsPerWord}s` } as CSSProperties}
    >
      <div className="browse-words__window">
        <div ref={track} className="browse-words__track" onFocus={bringIntoView}>
          <WordList words={words} />
          <WordList words={words} copy />
        </div>
      </div>
      <button
        type="button"
        className="browse-words__pause"
        aria-label={paused ? 'Move the words' : 'Stop the moving words'}
        onClick={() => setPaused(!paused)}
      >
        <Icon name={paused ? 'play' : 'pause'} />
      </button>
    </nav>
  );
}
