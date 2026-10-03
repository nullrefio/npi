import { Link } from 'react-router-dom'
import { pageList } from '../lib/pagination'

interface PagerProps {
  page: number
  pageCount: number
  buildHref: (page: number) => string
  pageSizes?: readonly number[]
  pageSize?: number
  buildPageSizeHref?: (pageSize: number) => string
}

export function Pager({
  page,
  pageCount,
  buildHref,
  pageSizes,
  pageSize,
  buildPageSizeHref,
}: PagerProps) {
  const showSizes = !!pageSizes && pageSize !== undefined && !!buildPageSizeHref
  if (pageCount <= 1 && !showSizes) return null
  return (
    <nav className="pager" aria-label="Results pages">
      <div className="pager-numbers">
        {page > 1 ? (
          <Link className="page-link" to={buildHref(page - 1)} rel="prev">
            Previous
          </Link>
        ) : (
          <span className="page-link is-disabled" aria-disabled="true">
            Previous
          </span>
        )}
        {pageList(page, pageCount).map((item, i) =>
          item === '…' ? (
            <span key={`e${i}`} className="page-ellipsis">
              …
            </span>
          ) : (
            <Link
              key={item}
              to={buildHref(item)}
              className={item === page ? 'page-link is-active' : 'page-link'}
              aria-current={item === page ? 'page' : undefined}
            >
              {item}
            </Link>
          ),
        )}
        {page < pageCount ? (
          <Link className="page-link" to={buildHref(page + 1)} rel="next">
            Next
          </Link>
        ) : (
          <span className="page-link is-disabled" aria-disabled="true">
            Next
          </span>
        )}
      </div>
      {showSizes ? (
        <div className="pager-sizes">
          <span className="muted">Per page</span>
          {pageSizes.map((size) => (
            <Link
              key={size}
              to={buildPageSizeHref(size)}
              className={size === pageSize ? 'page-link is-active' : 'page-link'}
              aria-current={size === pageSize ? 'true' : undefined}
            >
              {size}
            </Link>
          ))}
        </div>
      ) : null}
    </nav>
  )
}
