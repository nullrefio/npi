import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { StatusBadge } from './StatusBadge'

describe('StatusBadge', () => {
  it('shows Active', () => {
    render(<StatusBadge isActive />)
    expect(screen.getByText('Active')).toHaveClass('badge-active')
  })
  it('shows Excluded next to the registry status when an exclusion is in effect', () => {
    render(<StatusBadge isActive isExcluded />)
    expect(screen.getByText('Active')).toBeInTheDocument()
    expect(screen.getByText('Excluded')).toHaveClass('badge-excluded')
  })
  it('shows no Excluded badge by default', () => {
    render(<StatusBadge isActive />)
    expect(screen.queryByText('Excluded')).not.toBeInTheDocument()
  })
  it('shows Deactivated with its date', () => {
    render(<StatusBadge isActive={false} date="May 1, 2020" />)
    expect(screen.getByText('Deactivated May 1, 2020')).toHaveClass('badge-inactive')
  })
})
