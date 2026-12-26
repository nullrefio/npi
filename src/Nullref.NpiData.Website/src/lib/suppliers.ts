import type { SupplierSearch } from './api'

export const PAGE_SIZE = 25
export const MAX_PAGES = 400

/** The filters live in the address, so a search can be shared and the back button works. */
export function parseSupplierParams(params: URLSearchParams): SupplierSearch {
  const page = Number.parseInt(params.get('page') ?? '1', 10)
  return {
    search: params.get('q') ?? '',
    state: (params.get('state') ?? '').toUpperCase().slice(0, 2),
    categories: params.getAll('category').slice(0, 10),
    acceptsAssignment: params.get('assignment') === '1',
    pageNumber: Number.isFinite(page) && page > 0 ? Math.min(page, MAX_PAGES) : 1,
    pageSize: PAGE_SIZE,
  }
}

export function serializeSupplierParams(s: SupplierSearch): URLSearchParams {
  const q = new URLSearchParams()
  if (s.search.trim()) q.set('q', s.search.trim())
  if (s.state) q.set('state', s.state)
  for (const c of s.categories) q.append('category', c)
  if (s.acceptsAssignment) q.set('assignment', '1')
  if (s.pageNumber > 1) q.set('page', String(s.pageNumber))
  return q
}

/** What the file says about Medicare assignment, in words. Not stated is not a "no". */
export function assignmentText(value: boolean | null | undefined): string {
  if (value === true) return 'Accepts Medicare assignment'
  if (value === false) return 'The file says it does not accept Medicare assignment'
  return 'Not stated in the file'
}
