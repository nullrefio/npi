import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'
import { ExclusionBanner, OIG_SEARCH_URL, SAM_SEARCH_URL } from './ExclusionBanner'

function renderBanner(
  exclusions: Parameters<typeof ExclusionBanner>[0]['exclusions'],
  samExclusions: Parameters<typeof ExclusionBanner>[0]['samExclusions'] = [],
  stateExclusions: Parameters<typeof ExclusionBanner>[0]['stateExclusions'] = [],
) {
  return render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>
        <ExclusionBanner exclusions={exclusions} samExclusions={samExclusions} stateExclusions={stateExclusions} />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('ExclusionBanner', () => {
  it('renders nothing when no exclusion is in effect', () => {
    const { container } = renderBanner([])
    expect(container).toBeEmptyDOMElement()
  })

  it('states the date and authority factually and links to OIG to verify', () => {
    renderBanner([
      { since: 'Mar 12, 2024', authority: '1128(b)(4)', description: 'license revocation, suspension or surrender', listedAs: 'PHYSICIAN (MD)' },
    ])
    expect(screen.getByText('Listed on the HHS-OIG exclusion list')).toBeInTheDocument()
    expect(screen.getByText(/Listed since Mar 12, 2024, type 1128\(b\)\(4\)/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Verify on OIG/ })).toHaveAttribute('href', OIG_SEARCH_URL)
    expect(screen.getByText(/exact NPI only/)).toBeInTheDocument()
    expect(screen.queryByText('Listed on the SAM.gov exclusions list')).not.toBeInTheDocument()
  })

  it('shows a SAM-only listing with SAM wording and a caution that the NPI may belong to someone else', () => {
    renderBanner([], [
      { since: 'Apr 1, 2022', agency: 'OPM', classification: 'Individual', type: 'Prohibition/Restriction', program: 'Reciprocal', until: 'Indefinite' },
    ])
    expect(screen.getByText('Listed on the SAM.gov exclusions list')).toBeInTheDocument()
    expect(screen.queryByText('Listed on the HHS-OIG exclusion list')).not.toBeInTheDocument()
    expect(screen.getByText(/Listed since Apr 1, 2022 by OPM, Prohibition\/Restriction, Reciprocal program, Individual\. Term: Indefinite\./)).toBeInTheDocument()
    expect(screen.getByText(/entered for a different person or an employer/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Verify on SAM\.gov/ })).toHaveAttribute('href', SAM_SEARCH_URL)
  })

  it('shows a state-list-only listing with the state\'s wording and a link to the state\'s page', () => {
    renderBanner([], [], [
      { stateCode: 'IA', listName: 'Iowa Medicaid Sanctions List', action: 'Termination', since: 'Apr 2, 2024', until: 'Permanent or open-ended', url: 'https://example.test/ia' },
    ])
    expect(screen.getByText('Listed on a state Medicaid exclusion list')).toBeInTheDocument()
    expect(screen.queryByText('Listed on the HHS-OIG exclusion list')).not.toBeInTheDocument()
    expect(screen.getByText(/Iowa Medicaid Sanctions List; Termination; listed since Apr 2, 2024; term: Permanent or open-ended\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Verify on the state.s page \(IA\)/ })).toHaveAttribute('href', 'https://example.test/ia')
    expect(screen.getByText(/only some states.{1,3}lists are loaded/)).toBeInTheDocument()
  })

  it('shows both lists side by side without merging them', () => {
    renderBanner(
      [{ since: 'Mar 12, 2024', authority: '1128(b)(4)', description: '', listedAs: '' }],
      [{ since: 'Mar 12, 2024', agency: 'HHS', classification: 'Individual', type: 'Prohibition/Restriction', program: 'Reciprocal', until: 'Indefinite' }],
    )
    expect(screen.getByText('Listed on the HHS-OIG exclusion list')).toBeInTheDocument()
    expect(screen.getByText('Listed on the SAM.gov exclusions list')).toBeInTheDocument()
  })
})
