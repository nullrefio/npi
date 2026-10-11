import { Link, NavLink, useLocation } from 'react-router-dom'
import { ThemeToggle } from './ThemeToggle'

/** Ring-and-N mark, drawn inline so it follows the brand tokens. Keep in step with public/favicon.svg. */
function BrandMark() {
  return (
    <svg className="brand-mark" viewBox="0 0 64 64" aria-hidden="true" focusable="false">
      <circle cx="32" cy="32" r="26" fill="none" stroke="currentColor" strokeWidth="4" />
      <path
        d="M23 42V22l18 20V22"
        fill="none"
        stroke="currentColor"
        strokeWidth="5"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  )
}

export function Header() {
  // On Home the band continues into the hero (one band); elsewhere it is the header alone.
  const isHome = useLocation().pathname === '/'
  return (
    <header className={isHome ? 'site-header site-header-home' : 'site-header'}>
      <div className="container header-row">
        <Link to="/" className="brand">
          <BrandMark />
          NPI Data
        </Link>
        <nav aria-label="Main" className="nav">
          <NavLink to="/search">Provider search</NavLink>
          <NavLink to="/shortage-areas">Shortage map</NavLink>
          <NavLink to="/documentation">API docs</NavLink>
          <NavLink to="/about">About the data</NavLink>
        </nav>
        <div className="header-actions">
          <ThemeToggle />
          <Link className="nav-cta" to="/search">
            Search providers
          </Link>
        </div>
      </div>
    </header>
  )
}
