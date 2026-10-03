import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { pageList } from '../lib/pagination'
import { Pager } from './Pager'

const wrap = (ui: React.ReactElement) => render(<MemoryRouter>{ui}</MemoryRouter>)

describe('Pager', () => {
  it('renders nothing for a single page without page sizes', () => {
    const { container } = wrap(<Pager page={1} pageCount={1} buildHref={(p) => `?p=${p}`} />)
    expect(container).toBeEmptyDOMElement()
  })
  it('links previous/next and marks the current page', () => {
    wrap(<Pager page={2} pageCount={3} buildHref={(p) => `/s?p=${p}`} />)
    expect(screen.getByRole('link', { name: 'Previous' })).toHaveAttribute('href', '/s?p=1')
    expect(screen.getByRole('link', { name: 'Next' })).toHaveAttribute('href', '/s?p=3')
    expect(screen.getByRole('link', { name: '2' })).toHaveAttribute('aria-current', 'page')
  })
  it('disables previous on page 1 and next on the last page', () => {
    wrap(<Pager page={1} pageCount={1} pageSizes={[25]} pageSize={25} buildPageSizeHref={() => '/x'} buildHref={() => '/x'} />)
    expect(screen.queryByRole('link', { name: 'Previous' })).toBeNull()
    expect(screen.queryByRole('link', { name: 'Next' })).toBeNull()
  })
  it('offers page sizes', () => {
    wrap(<Pager page={1} pageCount={2} buildHref={() => '/x'} pageSizes={[25, 50]} pageSize={25} buildPageSizeHref={(s) => `/s?size=${s}`} />)
    expect(screen.getByRole('link', { name: '50' })).toHaveAttribute('href', '/s?size=50')
  })
  it('pageList elides long ranges', () => {
    expect(pageList(1, 5)).toEqual([1, 2, 3, 4, 5])
    expect(pageList(10, 20)).toEqual([1, '…', 9, 10, 11, '…', 20])
  })
})
