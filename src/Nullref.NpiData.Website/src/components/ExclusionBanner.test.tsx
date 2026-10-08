import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'
import { ExclusionBanner, OIG_SEARCH_URL } from './ExclusionBanner'

function renderBanner(exclusions: Parameters<typeof ExclusionBanner>[0]['exclusions']) {
  return render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>
        <ExclusionBanner exclusions={exclusions} />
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
  })
})
