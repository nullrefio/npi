import { lazy, Suspense } from 'react'
import { Route, Routes } from 'react-router-dom'
import { Header } from './components/Header'
import { Footer } from './components/Footer'

const HomePage = lazy(() => import('./pages/HomePage'))
const SearchPage = lazy(() => import('./pages/SearchPage'))
const ProviderPage = lazy(() => import('./pages/ProviderPage'))
const FacilityPage = lazy(() => import('./pages/FacilityPage'))
const ShortageMapPage = lazy(() => import('./pages/ShortageMapPage'))
const AboutPage = lazy(() => import('./pages/AboutPage'))
const DocumentationPage = lazy(() => import('./pages/DocumentationPage'))
const NotFoundPage = lazy(() => import('./pages/NotFoundPage'))

export function App() {
  return (
    <div className="app">
      <a className="skip-link" href="#main">
        Skip to content
      </a>
      <Header />
      <main id="main" className="main">
        <Suspense
          fallback={
            <p className="muted" role="status">
              Loading…
            </p>
          }
        >
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route path="/search" element={<SearchPage />} />
            <Route path="/provider/:npi" element={<ProviderPage />} />
            <Route path="/facility/:ccn" element={<FacilityPage />} />
            <Route path="/shortage-areas/:fips?" element={<ShortageMapPage />} />
            <Route path="/about" element={<AboutPage />} />
            <Route path="/documentation" element={<DocumentationPage />} />
            <Route path="*" element={<NotFoundPage />} />
          </Routes>
        </Suspense>
      </main>
      <Footer />
    </div>
  )
}
