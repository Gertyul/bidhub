import { useQuery } from '@tanstack/react-query';
import { Button, ButtonLink } from '@/shared/ui/Button';
import { paths } from '@/shared/lib/paths';
import { BrowseWords } from './BrowseWords';
import { CategoryIndex } from './CategoryIndex';
import { SceneNotice, SceneSkeleton } from '@/entities/lot/LotScene';
import { Hero } from './Hero';
import '@/shared/styles/sections.css';
import { lotsQuery } from '@/entities/lot/queries';
import { usePageTitle } from '@/shared/lib/usePageTitle';
import { HowItWorks } from './HowItWorks';
import { LaterLots } from './LaterLots';
import { StartingSoon } from './StartingSoon';

const soonCount = 5;
const homeQuery = lotsQuery({ sort: 'StartingSoon', pageSize: 20 });

export function HomePage() {
  usePageTitle();
  const { data, isPending, isPaused, refetch, isFetching } = useQuery(homeQuery);

  const renderFirstScreen = () => {
    if (data?.lots.length) return <Hero data={data} />;
    if (data) {
      return (
        <SceneNotice
          title="The next sale is being prepared"
          text="New lots appear here as soon as a moderator approves them."
          action={<ButtonLink to={paths.howItWorks}>How it works</ButtonLink>}
        />
      );
    }
    if (isPaused) {
      return (
        <SceneNotice
          title="You are offline"
          text="The lots will load as soon as the connection is back."
          announced
        />
      );
    }
    if (isPending) return <SceneSkeleton label="Loading lots" />;
    return (
      <SceneNotice
        title="The lots did not load"
        text="The server did not answer. Your connection may be fine, so try again in a moment."
        action={
          <Button sending={isFetching} onClick={() => void refetch()}>
            Try again
          </Button>
        }
        announced
      />
    );
  };

  const lots = data?.lots ?? [];
  const soon = lots.slice(1, 1 + soonCount);
  const later = lots.slice(1 + soonCount);

  return (
    <>
      <div id={soon.length === 0 ? 'starting-soon' : undefined}>{renderFirstScreen()}</div>
      {data && soon.length > 0 && <StartingSoon lots={soon} serverOffsetMs={data.serverOffsetMs} />}
      {data && later.length > 0 && <LaterLots lots={later} total={data.total} />}
      {data && data.total > 0 && <CategoryIndex counts={data.categories} lots={lots} />}
      {!(isPending && !isPaused) && <HowItWorks />}
      {data && data.total > 0 && <BrowseWords counts={data.categories} lots={lots} />}
    </>
  );
}
