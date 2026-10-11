import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ProviderChange } from '../lib/api'
import { RecordHistory } from './RecordHistory'

const change = (n: number, type: ProviderChange['changeType'] = 'NameChanged'): ProviderChange => ({
  sequence: n,
  npi: '1234567893',
  changeType: type,
  detectedTimestamp: '2026-09-02T10:00:00Z',
  summary: `Name changed to Person ${n}`,
})

describe('RecordHistory', () => {
  it('renders nothing without entries', () => {
    const { container } = render(<RecordHistory items={[]} />)
    expect(container).toBeEmptyDOMElement()
  })

  it('stays open for a few entries, dated and linked to the source', () => {
    const { container } = render(<RecordHistory items={[change(2), change(1, 'ExclusionAdded')]} />)
    expect(container.querySelector('details')).toHaveAttribute('open')
    expect(screen.getByText('Record history (2)')).toBeInTheDocument()
    expect(screen.getAllByText('Sep 2, 2026')).toHaveLength(2)
    expect(screen.getByText('Name changed to Person 2')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'HHS-OIG exclusions list' })).toHaveAttribute('href', expect.stringContaining('oig.hhs.gov'))
    expect(screen.getByRole('link', { name: 'NPPES registry' })).toHaveAttribute('href', expect.stringContaining('1234567893'))
  })

  it('collapses above five entries', () => {
    const { container } = render(<RecordHistory items={[1, 2, 3, 4, 5, 6].map((n) => change(n))} />)
    expect(container.querySelector('details')).not.toHaveAttribute('open')
  })
})
