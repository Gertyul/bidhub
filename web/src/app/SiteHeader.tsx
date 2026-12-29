import { Link, NavLink } from 'react-router';
import { paths } from '@/shared/lib/paths';
import { Icon } from '@/shared/ui/Icon';
import { SectionLink } from '@/shared/ui/SectionLink';
import './SiteHeader.css';
import { useHeaderState } from './useHeaderState';

export function SiteHeader() {
  const state = useHeaderState();

  return (
    <header className="site-header" data-state={state}>
      <Link to={paths.home} className="site-header__logo type-display">
        BidHub
      </Link>
      <nav aria-label="Main" className="site-header__nav">
        <NavLink to={paths.lots} end>
          Catalogue
        </NavLink>
        <SectionLink to={paths.startingSoon} className="site-header__extra">
          Starting soon
        </SectionLink>
        <SectionLink to={paths.howItWorks} className="site-header__extra">
          How it works
        </SectionLink>
      </nav>
      <Link to={paths.search} className="site-header__search">
        <Icon name="search" />
        <span>Search lots</span>
      </Link>
    </header>
  );
}
