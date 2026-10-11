// @vitest-environment jsdom
import { render } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { useDocumentMeta } from './useDocumentMeta'

function Page(props: { noindex?: boolean; canonical?: boolean }) {
  useDocumentMeta('T', 'D', props)
  return null
}

afterEach(() => {
  document.head.querySelectorAll('meta[name="robots"], link[rel="canonical"]').forEach((e) => e.remove())
})

describe('useDocumentMeta', () => {
  it('adds noindex and a canonical link without the query string, and removes them on unmount', () => {
    window.history.pushState({}, '', '/specialty/family-medicine?utm=x')
    const { unmount } = render(<Page noindex canonical />)
    expect(document.head.querySelector('meta[name="robots"]')?.getAttribute('content')).toBe('noindex,follow')
    expect(document.head.querySelector('link[rel="canonical"]')?.getAttribute('href')).toBe(
      `${window.location.origin}/specialty/family-medicine`,
    )
    unmount()
    expect(document.head.querySelector('meta[name="robots"]')).toBeNull()
    expect(document.head.querySelector('link[rel="canonical"]')).toBeNull()
  })

  it('adds nothing unless asked', () => {
    render(<Page />)
    expect(document.head.querySelector('meta[name="robots"]')).toBeNull()
    expect(document.head.querySelector('link[rel="canonical"]')).toBeNull()
  })
})
