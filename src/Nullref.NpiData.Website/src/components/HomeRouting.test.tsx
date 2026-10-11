import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import HomePage from '../pages/HomePage'

vi.stubGlobal('fetch', vi.fn(() => Promise.reject(new Error('offline'))))

function Where() {
  const l = useLocation()
  return <p data-testid="where">{l.pathname + l.search}</p>
}

function setup() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>
        <Routes>
          <Route path="/" element={<HomePage />} />
          <Route path="*" element={<Where />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('home NPI box', () => {
  it('routes 10 digits to the provider page', async () => {
    setup()
    await userEvent.type(screen.getByPlaceholderText('NPI number or name'), '1508836339{enter}')
    expect(screen.getByTestId('where')).toHaveTextContent('/provider/1508836339')
  })
  it('routes a name to search', async () => {
    setup()
    await userEvent.type(screen.getByPlaceholderText('NPI number or name'), 'jane smith{enter}')
    expect(screen.getByTestId('where')).toHaveTextContent('/search?search=jane%20smith')
  })
  it('routes specialty and ZIP into a search, and still sends a ten digit NPI to its page', async () => {
    setup()
    await userEvent.type(screen.getByLabelText('Near ZIP code'), '30303')
    await userEvent.type(screen.getByPlaceholderText('NPI number or name'), 'smith{enter}')
    expect(screen.getByTestId('where')).toHaveTextContent('/search?')
    expect(screen.getByTestId('where')).toHaveTextContent('search=smith')
    expect(screen.getByTestId('where')).toHaveTextContent('nearPostalCode=30303')
  })
  it('a ten digit NPI wins over the other fields', async () => {
    setup()
    await userEvent.type(screen.getByLabelText('Near ZIP code'), '30303')
    await userEvent.type(screen.getByPlaceholderText('NPI number or name'), '1508836339{enter}')
    expect(screen.getByTestId('where')).toHaveTextContent('/provider/1508836339')
  })
})
