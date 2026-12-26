import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { ExternalLink } from './ExternalLink'

describe('ExternalLink', () => {
  it('opens in a new tab without giving the new page access to this one', () => {
    render(<ExternalLink href="/api/swagger">API</ExternalLink>)
    const link = screen.getByRole('link', { name: /API/ })
    expect(link).toHaveAttribute('href', '/api/swagger')
    expect(link).toHaveAttribute('target', '_blank')
    expect(link).toHaveAttribute('rel', 'noopener noreferrer')
  })
  it('tells screen reader users that it opens a new tab', () => {
    render(<ExternalLink href="/api/swagger">API</ExternalLink>)
    expect(screen.getByRole('link', { name: 'API (opens in a new tab)' })).toBeInTheDocument()
  })
})
