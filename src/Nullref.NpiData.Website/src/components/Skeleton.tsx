export function SkeletonRows({ rows = 6 }: { rows?: number }) {
  return (
    <div className="skeleton-list" role="status" aria-label="Loading results">
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="skeleton-row" />
      ))}
    </div>
  )
}

function Bar({ w = '100%', h = '0.9rem', className }: { w?: string; h?: string; className?: string }) {
  return (
    <span
      className={className ? `sk-bar ${className}` : 'sk-bar'}
      style={{ width: w, height: h }}
      aria-hidden="true"
    />
  )
}

function SkeletonPanel({ lines = 3, span2 = false, tall = false }: { lines?: number; span2?: boolean; tall?: boolean }) {
  return (
    <div className={`panel sk-panel${span2 ? ' span-2' : ''}${tall ? ' sk-tall' : ''}`} aria-hidden="true">
      <Bar w="9rem" h="1.1rem" className="sk-title" />
      {Array.from({ length: lines }, (_, i) => (
        <Bar key={i} w={i === lines - 1 ? '60%' : `${88 - (i % 3) * 8}%`} />
      ))}
    </div>
  )
}

/**
 * Placeholder for the provider detail page while it loads. It reuses the real layout classes
 * (hero, facts strip, aside plus grid of panels, sources footer) and is sized to roughly match a
 * fully populated page, so the content swaps in without the page jumping.
 */
export function ProviderSkeleton() {
  return (
    <article className="sk-provider" role="status" aria-label="Loading provider">
      <p className="crumbs">
        <Bar w="8rem" h="0.9rem" />
      </p>

      <header className="profile-hero">
        <div className="profile-head">
          <span className="avatar avatar-lg sk-avatar" aria-hidden="true" />
          <div className="profile-id">
            <Bar w="9rem" h="0.8rem" />
            <Bar w="min(26rem, 80%)" h="2.4rem" className="sk-h1" />
            <div className="profile-tags">
              <Bar w="5rem" h="1.4rem" />
              <Bar w="6rem" h="1.4rem" />
              <Bar w="7rem" h="1.4rem" />
            </div>
            <Bar w="14rem" h="1.2rem" className="sk-gap" />
            <Bar w="11rem" h="1.2rem" className="sk-gap" />
          </div>
        </div>
        <div className="profile-actions">
          <Bar w="8.5rem" h="2.4rem" />
          <Bar w="6.5rem" h="2.4rem" />
          <Bar w="10rem" h="2.4rem" />
          <Bar w="4rem" h="2.4rem" />
        </div>
        <div className="facts">
          {Array.from({ length: 4 }, (_, i) => (
            <div key={i} className="fact">
              <Bar w="5rem" h="1.9rem" />
              <Bar w="7rem" h="0.8rem" className="sk-gap" />
            </div>
          ))}
        </div>
      </header>

      <div className="detail-layout">
        <aside className="detail-aside">
          <SkeletonPanel lines={8} />
        </aside>
        <div className="detail-grid">
          <SkeletonPanel lines={4} />
          <SkeletonPanel lines={4} />
          <SkeletonPanel lines={3} span2 />
          <SkeletonPanel lines={5} span2 />
          <SkeletonPanel lines={6} span2 tall />
          <SkeletonPanel lines={5} span2 tall />
          <SkeletonPanel lines={7} span2 tall />
          <SkeletonPanel lines={6} span2 tall />
          <SkeletonPanel lines={4} span2 />
          <SkeletonPanel lines={3} span2 />
        </div>
      </div>

      <footer className="page-sources" aria-hidden="true">
        <Bar w="11rem" h="1.1rem" />
        <Bar w="70%" className="sk-gap" />
        <Bar w="55%" className="sk-gap" />
        <Bar w="62%" className="sk-gap" />
      </footer>
    </article>
  )
}
