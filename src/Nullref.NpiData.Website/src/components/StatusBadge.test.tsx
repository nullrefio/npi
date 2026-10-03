import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { StatusBadge } from './StatusBadge'

describe('StatusBadge', () => {
  it('shows Active', () => {
    render(<StatusBadge isActive />)
    expect(screen.getByText('Active')).toHaveClass('badge-active')
  })
  it('shows Deactivated with its date', () => {
    render(<StatusBadge isActive={false} date="May 1, 2020" />)
    expect(screen.getByText('Deactivated May 1, 2020')).toHaveClass('badge-inactive')
  })
})
