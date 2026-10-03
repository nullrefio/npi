import { useState } from 'react'
import { Link, NavLink } from 'react-router-dom'
import { applyTheme, currentTheme } from '../lib/theme'

export function Header() {
  const [theme, setTheme] = useState(currentTheme)
  const toggle = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    applyTheme(next)
    setTheme(next)
  }
  return (
    <header className="site-header">
      <div className="container header-row">
        <Link to="/" className="brand">
          <span className="brand-mark" aria-hidden="true">
            NPI
          </span>{' '}
          Registry Lookup
        </Link>
        <nav aria-label="Main" className="nav">
          <NavLink to="/search">Search</NavLink>
          <NavLink to="/about">About</NavLink>
          <button
            type="button"
            className="btn btn-quiet"
            onClick={toggle}
            aria-pressed={theme === 'dark'}
          >
            {theme === 'dark' ? 'Light mode' : 'Dark mode'}
          </button>
        </nav>
      </div>
    </header>
  )
}
