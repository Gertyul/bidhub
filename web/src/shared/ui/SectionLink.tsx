import { Link, type LinkProps } from 'react-router';

const longestScrollMs = 1500;

const scrollSmoothly = () => {
  const root = document.documentElement;
  root.dataset.scroll = 'smooth';
  const stop = () => {
    clearTimeout(timer);
    document.removeEventListener('scrollend', stop);
    delete root.dataset.scroll;
  };
  const timer = setTimeout(stop, longestScrollMs);
  document.addEventListener('scrollend', stop);
};

export function SectionLink({ onClick, ...rest }: LinkProps) {
  return (
    <Link
      {...rest}
      onClick={(event) => {
        scrollSmoothly();
        onClick?.(event);
      }}
    />
  );
}
