import { paths } from '@/shared/lib/paths';
import { usePageTitle } from '@/shared/lib/usePageTitle';
import { ButtonLink } from '@/shared/ui/Button';

export function NotFoundPage() {
  usePageTitle('Page not found');

  return (
    <section className="grid min-h-[80svh] place-content-center justify-items-center px-4 pt-24 text-center">
      <h1 className="type-display text-headline text-balance">This page does not exist</h1>
      <p className="mt-3 text-soft">The address may be wrong, or the page has moved.</p>
      <ButtonLink to={paths.home} className="mt-7">
        Go to the home page
      </ButtonLink>
    </section>
  );
}
