import { lazy, Suspense } from 'react'
import { Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { Header } from './components/Header'
import { Footer } from './components/Footer'

const HomePage = lazy(() => import('./pages/HomePage'))
const SearchPage = lazy(() => import('./pages/SearchPage'))
const SpecialtyLandingPage = lazy(() => import('./pages/SpecialtyLandingPage'))
const LocationLandingPage = lazy(() => import('./pages/LocationLandingPage'))
const ProviderPage = lazy(() => import('./pages/ProviderPage'))
const FacilityPage = lazy(() => import('./pages/FacilityPage'))
const OrganizationPage = lazy(() => import('./pages/OrganizationPage'))
const OrganizationsPage = lazy(() => import('./pages/OrganizationsPage'))
const MarketPage = lazy(() => import('./pages/MarketPage'))
const OwnershipPage = lazy(() => import('./pages/OwnershipPage'))
const StaffingDemandPage = lazy(() => import('./pages/StaffingDemandPage'))
const OwnerPage = lazy(() => import('./pages/OwnerPage'))
const EquipmentSuppliersPage = lazy(() => import('./pages/EquipmentSuppliersPage'))
const EquipmentSupplierPage = lazy(() => import('./pages/EquipmentSupplierPage'))
const ShortageMapPage = lazy(() => import('./pages/ShortageMapPage'))
const PricePage = lazy(() => import('./pages/PricePage'))
const VaFacilityPage = lazy(() => import('./pages/VaFacilityPage'))
const ChangesPage = lazy(() => import('./pages/ChangesPage'))
const SourcesPage = lazy(() => import('./pages/SourcesPage'))
const VerifyPage = lazy(() => import('./pages/VerifyPage'))
const AboutPage = lazy(() => import('./pages/AboutPage'))
const DocumentationPage = lazy(() => import('./pages/DocumentationPage'))
const TermsPage = lazy(() => import('./pages/TermsPage'))
const PrivacyPage = lazy(() => import('./pages/PrivacyPage'))
const DataDisclaimerPage = lazy(() => import('./pages/DataDisclaimerPage'))
const RemovalPage = lazy(() => import('./pages/RemovalPage'))
const NotFoundPage = lazy(() => import('./pages/NotFoundPage'))

export function App() {
  // Home draws its own full-width bands, so its <main> has no width limit or padding.
  const isHome = useLocation().pathname === '/'
  return (
    <div className="app">
      <a className="skip-link" href="#main">
        Skip to content
      </a>
      <Header />
      <main id="main" className={isHome ? 'main main-home' : 'main'}>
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
            <Route path="/specialty/:slug?/:state?/:city?" element={<SpecialtyLandingPage />} />
            <Route path="/location/:state?/:city?" element={<LocationLandingPage />} />
            <Route path="/provider/:npi" element={<ProviderPage />} />
            <Route path="/facility/:ccn" element={<FacilityPage />} />
            <Route path="/organization/:npi" element={<OrganizationPage />} />
            <Route path="/organizations" element={<OrganizationsPage />} />
            <Route path="/market" element={<MarketPage />} />
            <Route path="/market/:slug" element={<MarketPage />} />
            <Route path="/market/:slug/metro/:cbsa" element={<MarketPage />} />
            <Route path="/market/:slug/county/:fips" element={<MarketPage />} />
            <Route path="/market/:slug/:state" element={<MarketPage />} />
            <Route path="/ownership" element={<OwnershipPage />} />
            <Route path="/staffing-demand" element={<StaffingDemandPage />} />
            <Route path="/owner/:pacId" element={<OwnerPage />} />
            <Route path="/equipment-suppliers" element={<EquipmentSuppliersPage />} />
            <Route path="/equipment-suppliers/:id" element={<EquipmentSupplierPage />} />
            <Route path="/shortage-areas/:fips?" element={<ShortageMapPage />} />
            <Route path="/map" element={<Navigate to="/shortage-areas?discipline=Market" replace />} />
            <Route path="/price/:hcpcsCode?" element={<PricePage />} />
            <Route path="/va-facility/:id?" element={<VaFacilityPage />} />
            <Route path="/changes" element={<ChangesPage />} />
            <Route path="/sources" element={<SourcesPage />} />
            <Route path="/verify" element={<VerifyPage />} />
            <Route path="/about" element={<AboutPage />} />
            <Route path="/documentation" element={<DocumentationPage />} />
            <Route path="/terms" element={<TermsPage />} />
            <Route path="/privacy" element={<PrivacyPage />} />
            <Route path="/data-disclaimer" element={<DataDisclaimerPage />} />
            <Route path="/removal" element={<RemovalPage />} />
            <Route path="*" element={<NotFoundPage />} />
          </Routes>
        </Suspense>
      </main>
      <Footer />
    </div>
  )
}
