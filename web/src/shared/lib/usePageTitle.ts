import { useEffect } from 'react';

const siteTitle = 'BidHub: online auctions';

export const usePageTitle = (title?: string) => {
  useEffect(() => {
    document.title = title ? `${title} | BidHub` : siteTitle;
  }, [title]);
};
