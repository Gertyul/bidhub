import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { bidStep } from '@/entities/lot/bidStep';
import { findCategory } from '@/entities/lot/categories';
import { LotScene, SceneNotice, SceneSkeleton } from '@/entities/lot/LotScene';
import { categoriesQuery, findKnownLot, lotQuery } from '@/entities/lot/queries';
import { Thumbnail } from '@/entities/lot/Thumbnail';
import type { LotDetails, UpcomingLot } from '@/entities/lot/upcoming';
import { useSecondsLeft } from '@/entities/lot/useSecondsLeft';
import { ApiError } from '@/shared/api/client';
import { formatMoney } from '@/shared/lib/money';
import { paths } from '@/shared/lib/paths';
import { revealCalmly } from '@/shared/lib/reveal';
import { formatFullTime } from '@/shared/lib/time';
import { usePageTitle } from '@/shared/lib/usePageTitle';
import { Button, ButtonLink } from '@/shared/ui/Button';
import { Skeleton } from '@/shared/ui/Skeleton';
import '@/shared/styles/sections.css';
import './LotPage.css';
import { MoreLots } from './MoreLots';

const nameFromKey = (key: string) => {
  const words = key.replace(/([A-Z])/g, ' $1').toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
};

const showValue = (value: boolean | number | string) =>
  typeof value === 'boolean' ? (value ? 'Yes' : 'No') : String(value);

function LotTrail({ lot }: { lot: { category: string; number: number } }) {
  return (
    <>
      <Link to={paths.lots}>Catalogue</Link>
      <Link to={paths.category(lot.category)}>{findCategory(lot.category).name}</Link>
      <span>Lot {lot.number}</span>
    </>
  );
}

function LotStory({ lot }: { lot: LotDetails }) {
  const { data: definitions, isPending } = useQuery(categoriesQuery);
  const names = new Map(
    definitions
      ?.find(({ key }) => key === lot.category)
      ?.attributes.map(({ key, name }) => [key, name] as const),
  );

  return (
    <section className="page-section lot-facts" aria-labelledby="story-title">
      <h2 ref={revealCalmly} id="story-title" className="type-display">
        About this lot
      </h2>
      <div>
        {lot.story && (
          <p ref={revealCalmly} className="lot-facts__story">
            {lot.story}
          </p>
        )}
        <dl>
          {Object.entries(lot.attributes).map(([key, value]) => (
            <div key={key} ref={revealCalmly}>
              <dt>{isPending ? <Skeleton className="h-5 w-28" /> : (names.get(key) ?? nameFromKey(key))}</dt>
              <dd>{showValue(value)}</dd>
            </div>
          ))}
        </dl>
      </div>
    </section>
  );
}

function LotBidding({ lot }: { lot: LotDetails }) {
  const facts = [
    ['Opens', formatFullTime(lot.startsAt)],
    ['Closes', `${formatFullTime(lot.endsAt)}, later if someone bids in the last 30 seconds`],
    ['Starting price', formatMoney(lot.priceCents)],
    ['Bid step at this price', `${formatMoney(bidStep(lot.priceCents))}, it grows with the price`],
  ];

  return (
    <section className="page-section lot-facts" aria-labelledby="bidding-title">
      <h2 ref={revealCalmly} id="bidding-title" className="type-display">
        Bidding
      </h2>
      <dl className="type-figures">
        {facts.map(([name, value]) => (
          <div key={name} ref={revealCalmly}>
            <dt>{name}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}

type ShownLotProps = { lot: LotDetails; serverOffsetMs: number; preview: UpcomingLot | undefined };

function ShownLot({ lot, serverOffsetMs, preview }: ShownLotProps) {
  const [photoIndex, setPhotoIndex] = useState(0);
  const opened = useSecondsLeft(lot.startsAt, serverOffsetMs) === 0;
  const photo = lot.photos[photoIndex] ?? lot.photos[0];
  const image = photo?.image.src === preview?.image?.src ? preview?.image : photo?.image;

  return (
    <LotScene
      lot={lot}
      image={image ?? null}
      label={`Lot ${lot.number}`}
      trail={<LotTrail lot={lot} />}
      serverOffsetMs={serverOffsetMs}
      opened={opened}
      preview={Boolean(preview)}
      flightId={lot.id}
      className="hero--lot"
      action={
        <div>
          <p className="lot-opening type-figures">
            {opened
              ? 'The start time has come, but bidding has not opened yet.'
              : `Bidding opens ${formatFullTime(lot.startsAt)}`}
          </p>
          {lot.photos.length > 1 && (
            <ul className="lot-photos">
              {lot.photos.map(({ thumbnailSrc }, index) => (
                <li key={thumbnailSrc}>
                  <button
                    type="button"
                    aria-label={`Photo ${index + 1} of ${lot.photos.length}`}
                    aria-pressed={photo === lot.photos[index]}
                    onClick={() => setPhotoIndex(index)}
                  >
                    <Thumbnail src={thumbnailSrc} />
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      }
    />
  );
}

const previewDetails = (lot: UpcomingLot): LotDetails => ({
  ...lot,
  story: null,
  attributes: {},
  photos: lot.image ? [{ image: lot.image, thumbnailSrc: lot.thumbnailSrc ?? '' }] : [],
  endsAt: lot.startsAt,
});

function LotView({ id }: { id: string }) {
  const client = useQueryClient();
  const [known] = useState(() => findKnownLot(client, id));
  const { data, error, isPending, isPaused, isFetching, refetch } = useQuery(lotQuery(id));
  usePageTitle(data?.lot.title ?? known?.lot.title ?? 'Lot');
  const waiting = known && isPending ? known : undefined;
  const lot = data?.lot ?? (waiting && previewDetails(waiting.lot));

  if (lot) {
    return (
      <>
        <ShownLot
          lot={lot}
          serverOffsetMs={data?.serverOffsetMs ?? known?.serverOffsetMs ?? 0}
          preview={known?.lot}
        />
        {data && (
          <>
            <LotStory lot={data.lot} />
            <LotBidding lot={data.lot} />
            <MoreLots lot={data.lot} />
          </>
        )}
      </>
    );
  }
  if (isPaused) {
    return (
      <SceneNotice
        title="You are offline"
        text="The lot will load as soon as the connection is back."
        announced
      />
    );
  }
  if (isPending) return <SceneSkeleton label="Loading the lot" />;
  if (error instanceof ApiError && error.status === 404) {
    return (
      <SceneNotice
        title="This lot is not here"
        text="It may have been removed, or the address is wrong."
        action={<ButtonLink to={paths.lots}>See the catalogue</ButtonLink>}
      />
    );
  }
  return (
    <SceneNotice
      title="The lot did not load"
      text="The server did not answer. Try again in a moment."
      action={
        <Button sending={isFetching} onClick={() => void refetch()}>
          Try again
        </Button>
      }
      announced
    />
  );
}

export function LotPage() {
  const { id = '' } = useParams();
  return <LotView key={id} id={id} />;
}
