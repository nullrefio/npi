import { Link } from 'react-router-dom'

export function LandingNotFound({ what, hub, hubLabel }: { what: string; hub: string; hubLabel: string }) {
  return (
    <section className="card" role="alert">
      <h1>No page for {what}</h1>
      <p>
        There is nothing listed for that. <Link to={hub}>{hubLabel}</Link>.
      </p>
    </section>
  )
}
