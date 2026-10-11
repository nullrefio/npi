import { useEffect } from 'react'

export interface DocumentMetaOptions {
  /** Ask search engines not to index this page (thin landing pages, search results). */
  noindex?: boolean
  /** Add a canonical link to this page's own path on the current origin (query string dropped). */
  canonical?: boolean
}

function head(selector: string, create: () => HTMLElement): { el: HTMLElement; created: boolean } {
  const found = document.head.querySelector<HTMLElement>(selector)
  if (found) return { el: found, created: false }
  const el = create()
  document.head.appendChild(el)
  return { el, created: true }
}

/** Sets the page title and meta description, plus optional robots/canonical tags; restores everything on unmount. */
export function useDocumentMeta(title: string, description?: string, options: DocumentMetaOptions = {}): void {
  const { noindex = false, canonical = false } = options
  useEffect(() => {
    const previous = document.title
    document.title = title
    let meta = document.querySelector('meta[name="description"]')
    const previousDescription = meta?.getAttribute('content') ?? null
    if (description) {
      if (!meta) {
        meta = document.createElement('meta')
        meta.setAttribute('name', 'description')
        document.head.appendChild(meta)
      }
      meta.setAttribute('content', description)
    }
    const cleanups: Array<() => void> = []
    if (noindex) {
      const { el, created } = head('meta[name="robots"]', () => {
        const m = document.createElement('meta')
        m.setAttribute('name', 'robots')
        return m
      })
      const before = el.getAttribute('content')
      el.setAttribute('content', 'noindex,follow')
      cleanups.push(() => (created ? el.remove() : el.setAttribute('content', before ?? '')))
    }
    if (canonical) {
      const { el, created } = head('link[rel="canonical"]', () => {
        const l = document.createElement('link')
        l.setAttribute('rel', 'canonical')
        return l
      })
      const before = el.getAttribute('href')
      el.setAttribute('href', `${window.location.origin}${window.location.pathname}`)
      cleanups.push(() => (created ? el.remove() : el.setAttribute('href', before ?? '')))
    }
    return () => {
      document.title = previous
      if (description && meta && previousDescription !== null)
        meta.setAttribute('content', previousDescription)
      cleanups.forEach((c) => c())
    }
  }, [title, description, noindex, canonical])
}
