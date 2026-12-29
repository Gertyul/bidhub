import { Link } from 'react-router';
import { paths } from '@/shared/lib/paths';
import { SectionLink } from '@/shared/ui/SectionLink';
import './SiteFooter.css';

export function SiteFooter() {
  return (
    <footer className="site-footer">
      <div className="site-footer__top">
        <p className="type-display text-[34px] text-balance">One object, one light, one price.</p>
        <nav aria-label="Footer" className="site-footer__nav">
          <Link to={paths.lots}>Catalogue</Link>
          <SectionLink to={paths.startingSoon}>Starting soon</SectionLink>
          <SectionLink to={paths.howItWorks}>How it works</SectionLink>
        </nav>
      </div>
      <p aria-hidden="true" className="site-footer__mark type-display">
        BidHub
      </p>
      <div className="site-footer__legal">
        <span>© 2026 BidHub. Demo balance only, no real payments.</span>
        <span>Photographs of demo lots: The Cleveland Museum of Art, CC0. Prices are fictional.</span>
      </div>
    </footer>
  );
}
