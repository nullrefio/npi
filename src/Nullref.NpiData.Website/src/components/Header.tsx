import { useEffect, useState } from 'react'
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
  const { pathname } = useLocation()
  // On Home the band continues into the hero (one band); elsewhere it is the header alone.
  const isHome = pathname === '/'
  // Under 760px the nav is a slide-out menu behind a hamburger button; on wider screens it is inline.
  // The menu is open only for the page it was opened on, so following a link closes it.
  const [openAt, setOpenAt] = useState<string | null>(null)
  const open = openAt === pathname
  const setOpen = (value: boolean) => setOpenAt(value ? pathname : null)
  useEffect(() => {
    if (!open) return
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setOpenAt(null)
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [open])
  const cls = ['site-header', isHome ? 'site-header-home' : '', open ? 'menu-open' : '']
    .filter(Boolean)
    .join(' ')
  return (
    <header className={cls}>
      <div className="container header-row">
        <Link to="/" className="brand">
          <BrandMark />
          NPI Data
        </Link>
        <div className="header-actions">
          <ThemeToggle />
          <Link className="nav-cta" to="/search">
            Search providers
          </Link>
          <button
            type="button"
            className="menu-button"
            aria-expanded={open}
            aria-controls="main-nav"
            aria-label={open ? 'Close menu' : 'Open menu'}
            onClick={() => setOpen(!open)}
          >
            <svg
              width="22"
              height="22"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
              aria-hidden="true"
              focusable="false"
            >
              {open ? <path d="M6 6l12 12M18 6L6 18" /> : <path d="M4 7h16M4 12h16M4 17h16" />}
            </svg>
          </button>
        </div>
        <nav aria-label="Main" className="nav" id="main-nav">
          <NavLink to="/search">Provider search</NavLink>
          <NavLink to="/shortage-areas">Shortage map</NavLink>
          <NavLink to="/price">Medicare prices</NavLink>
          <NavLink to="/documentation">API docs</NavLink>
          <NavLink to="/about">About the data</NavLink>
        </nav>
      </div>
      <button
        type="button"
        className="menu-backdrop"
        tabIndex={-1}
        aria-hidden="true"
        onClick={() => setOpen(false)}
      />
    </header>
  )
}
