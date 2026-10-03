import { useEffect } from 'react'

/** Sets the page title and meta description; restores the title on unmount. */
export function useDocumentMeta(title: string, description?: string): void {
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
    return () => {
      document.title = previous
      if (description && meta && previousDescription !== null)
        meta.setAttribute('content', previousDescription)
    }
  }, [title, description])
}
