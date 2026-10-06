import { Link, NavLink } from 'react-router-dom'
import { ExternalLink } from './ExternalLink'
import { ThemeToggle } from './ThemeToggle'

export function Header() {
  return (
    <header className="site-header">
      <div className="container header-row">
        <Link to="/" className="brand">
          <span className="brand-mark" aria-hidden="true">
            NPI
          </span>
          Registry Lookup
        </Link>
        <nav aria-label="Main" className="nav">
          <NavLink to="/search">Search</NavLink>
          <NavLink to="/shortage-areas">Shortage map</NavLink>
          <NavLink to="/about">About</NavLink>
          <ExternalLink href="/api/swagger">API</ExternalLink>
          <ThemeToggle />
          <Link className="nav-cta" to="/search">
            Find a provider
          </Link>
        </nav>
      </div>
    </header>
  )
}
