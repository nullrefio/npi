import { keepPreviousData, useQuery } from '@tanstack/react-query'
import {
  fetchChangeFeed,
  fetchAreaCounty,
  fetchFeeSchedule,
  fetchFeeScheduleCounties,
  fetchCountyDetail,
  fetchCountySupply,
  fetchSupplyGroups,
  fetchCountyGeo,
  fetchCountySummary,
  fetchFacility,
  fetchSpecialtyInsights,
  fetchLocationInsights,
  fetchRegistryInsights,
  fetchCountyInsights,
  fetchFacilityClinicianSpecialties,
  fetchWeeklyChanges,
  fetchMarketBrief,
  fetchMarketMetric,
  fetchMarketSpecialties,
  fetchOrganization,
  fetchOwner,
  fetchOwners,
  fetchOwnershipPoints,
  fetchOwnershipSummary,
  fetchStaffingHospitals,
  fetchStaffingNursingHomes,
  fetchStaffingSummary,
  fetchOrganizationClinicians,
  fetchOrganizationLeaderboard,
  fetchMapPoints,
  fetchVaFacility,
  fetchLandingSpecialties,
  fetchLandingStates,
  fetchLandingSpecialty,
  fetchLandingSpecialtyState,
  fetchLandingSpecialtyCity,
  fetchLandingLocationState,
  fetchLandingLocationCity,
  searchVaFacilities,
  fetchFeatures,
  fetchHealth,
  fetchImportSources,
  fetchStateExclusionCoverage,
  fetchLatestImportRun,
  fetchSourceCatalog,
  fetchProvider,
  fetchProviderHistory,
  fetchSourceRun,
  fetchStateOutlines,
  fetchSupplier,
  fetchSupplierCategories,
  searchFacilities,
  searchFacilitiesByOwner,
  searchSuppliers,
  searchProviders,
  searchTaxonomies,
} from './api'
import type {
  ChangeFeedRequest,
  MarketAreaRequest,
  MarketMetric,
  OrganizationCliniciansRequest,
  OrganizationLeaderboardRequest,
  OwnershipFilters,
  StaffingFilters,
  SupplierSearch,
} from './api'
import type { SearchState } from './searchParams'

export const queryKeys = {
  providerSearch: (state: SearchState) => ['provider', 'search', state] as const,
  provider: (npi: string) => ['provider', npi] as const,
  taxonomies: (search: string) => ['taxonomy', search] as const,
  latestImport: () => ['import-run', 'latest'] as const,
  sourceCatalog: () => ['source'] as const,
  importSources: () => ['import-run', 'sources'] as const,
  stateExclusionCoverage: () => ['import-run', 'state-exclusion-coverage'] as const,
  health: () => ['health'] as const,
  features: () => ['feature'] as const,
  sourceRun: (kind: string) => ['import-run', 'source', kind] as const,
  facility: (ccn: string) => ['facility', ccn] as const,
  organization: (npi: string) => ['organization', npi] as const,
  organizationClinicians: (npi: string, r: OrganizationCliniciansRequest) => ['organization', npi, 'clinicians', r] as const,
  organizationLeaderboard: (r: OrganizationLeaderboardRequest) => ['organization', 'leaderboard', r] as const,
  marketSpecialties: ['market', 'specialties'] as const,
  marketMetric: (metric: string, slug: string, group: string) => ['market', 'metric', metric, slug, group] as const,
  marketBrief: (slug: string, a: MarketAreaRequest) => ['market', slug, a] as const,
  ownershipSummary: (f: OwnershipFilters) => ['ownership', 'summary', f] as const,
  owners: (f: OwnershipFilters, page: number) => ['ownership', 'owners', f, page] as const,
  owner: (pac: string) => ['ownership', 'owner', pac] as const,
  ownershipPoints: (f: OwnershipFilters) => ['map-point', 'ownership', f] as const,
  staffingSummary: (state: string) => ['staffing', 'summary', state] as const,
  staffingHospitals: (f: StaffingFilters, page: number, pageSize: number) => ['staffing', 'hospitals', f, page, pageSize] as const,
  staffingNursingHomes: (f: StaffingFilters, page: number, pageSize: number) => ['staffing', 'nursing-homes', f, page, pageSize] as const,
  facilities: (search: string, only340B = false) => ['facility', 'search', search, only340B] as const,
  facilitiesByOwner: (pac: string) => ['facility', 'owner', pac] as const,
  mapPoints: (layer: string) => ['map-point', layer] as const,
  landing: (...parts: string[]) => ['landing', ...parts] as const,
  vaFacility: (id: string) => ['va-facility', id] as const,
  vaFacilities: (search: string) => ['va-facility', 'search', search] as const,
  countySummary: () => ['shortage-area', 'county-summary'] as const,
  countyDetail: (fips: string) => ['shortage-area', 'county', fips] as const,
  feeSchedule: (code: string, year: number | null) => ['fee-schedule', code, year] as const,
  feeScheduleCounties: (code: string, year: number | null) =>
    ['fee-schedule', code, 'counties', year] as const,
  areaCounty: (fips: string) => ['area', 'county', fips] as const,
  countySupply: (group: string) => ['area', 'county-supply', group] as const,
  history: (npi: string) => ['provider', npi, 'history'] as const,
  changeFeed: (r: ChangeFeedRequest) => ['provider', 'changes', r] as const,
}

/** Always enabled: an empty search is valid and returns the first page of everyone (active providers). */
export function useProviderSearch(state: SearchState) {
  return useQuery({
    queryKey: queryKeys.providerSearch(state),
    queryFn: () => searchProviders(state),
    placeholderData: keepPreviousData,
  })
}

export const useProvider = (npi: string) =>
  useQuery({ queryKey: queryKeys.provider(npi), queryFn: () => fetchProvider(npi) })

export const useTaxonomySearch = (search: string) =>
  useQuery({
    queryKey: queryKeys.taxonomies(search),
    queryFn: () => searchTaxonomies(search),
    enabled: search.trim().length >= 2,
  })

export const useLatestImport = () =>
  useQuery({ queryKey: queryKeys.latestImport(), queryFn: fetchLatestImportRun, retry: false })

export const useSourceCatalog = () =>
  useQuery({ queryKey: queryKeys.sourceCatalog(), queryFn: fetchSourceCatalog, retry: false })

export const useImportSources = () =>
  useQuery({ queryKey: queryKeys.importSources(), queryFn: fetchImportSources, retry: false })

export const useStateExclusionCoverage = () =>
  useQuery({ queryKey: queryKeys.stateExclusionCoverage(), queryFn: fetchStateExclusionCoverage, retry: false })

/** Which sources are stale, for the About page's table. Optional decoration: a failure just means no marker. */
export const useHealth = () =>
  useQuery({ queryKey: queryKeys.health(), queryFn: fetchHealth, retry: false })

/**
 * The release switches. A failure or a slow answer means every feature is off, never on: an unreleased feature must not appear by accident.
 * Cached for the session; a switch changes only on a deploy.
 */
export const useFeatures = () =>
  useQuery({
    queryKey: queryKeys.features(),
    queryFn: fetchFeatures,
    retry: false,
    staleTime: Infinity,
    select: (f) => ({
      bulkVerify: f.bulkVerify === true,
      exclusionBanner: f.exclusionBanner === true,
      recruiterSignals: f.recruiterSignals === true,
      changeHistoryStart: f.changeHistoryStart ?? null,
    }),
  })

/** The as-of date of one source. A 404 (never loaded) is an ordinary answer, so it is not retried; the section then shows no date. */
export const useSourceRun = (kind: string) =>
  useQuery({
    queryKey: queryKeys.sourceRun(kind),
    queryFn: () => fetchSourceRun(kind),
    retry: false,
  })

export const useFacility = (ccn: string) =>
  useQuery({
    queryKey: queryKeys.facility(ccn),
    queryFn: () => fetchFacility(ccn),
    enabled: ccn !== '',
  })

/** The market briefs are computed tables read through an hour-long server cache: fetched once per visit, never retried (a 404 is an answer). */
export const useMarketSpecialties = () =>
  useQuery({ queryKey: queryKeys.marketSpecialties, queryFn: fetchMarketSpecialties, staleTime: 60 * 60 * 1000, retry: false })

/** One county metric across the country: an hour-long server cache, so fetched once per visit. A 404 (a switched-off metric) is an answer. */
export const useMarketMetric = (metric: MarketMetric, target: { slug?: string; group?: string }, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.marketMetric(metric, target.slug ?? '', target.group ?? ''),
    queryFn: () => fetchMarketMetric(metric, target),
    staleTime: 60 * 60 * 1000,
    retry: false,
    enabled,
  })

export const useMarketBrief = (slug: string, area: MarketAreaRequest, enabled = true) =>
  useQuery({
    queryKey: queryKeys.marketBrief(slug, area),
    queryFn: () => fetchMarketBrief(slug, area),
    enabled: enabled && slug !== '',
    staleTime: 60 * 60 * 1000,
    retry: false,
  })

export const useOrganization = (npi: string) =>
  useQuery({
    queryKey: queryKeys.organization(npi),
    queryFn: () => fetchOrganization(npi),
    enabled: /^\d{10}$/.test(npi),
    retry: false,
  })

export const useOrganizationClinicians = (npi: string, r: OrganizationCliniciansRequest, enabled = true) =>
  useQuery({
    queryKey: queryKeys.organizationClinicians(npi, r),
    queryFn: () => fetchOrganizationClinicians(npi, r),
    enabled: enabled && /^\d{10}$/.test(npi),
    placeholderData: keepPreviousData,
  })

export const useOrganizationLeaderboard = (r: OrganizationLeaderboardRequest) =>
  useQuery({
    queryKey: queryKeys.organizationLeaderboard(r),
    queryFn: () => fetchOrganizationLeaderboard(r),
    placeholderData: keepPreviousData,
  })

export const useOwnershipSummary = (f: OwnershipFilters) =>
  useQuery({ queryKey: queryKeys.ownershipSummary(f), queryFn: () => fetchOwnershipSummary(f), placeholderData: keepPreviousData })

export const useOwners = (f: OwnershipFilters, page: number, pageSize: number) =>
  useQuery({
    queryKey: queryKeys.owners(f, page),
    queryFn: () => fetchOwners({ ...f, pageNumber: page, pageSize }),
    placeholderData: keepPreviousData,
  })

export const useStaffingSummary = (state: string) =>
  useQuery({ queryKey: queryKeys.staffingSummary(state), queryFn: () => fetchStaffingSummary(state), placeholderData: keepPreviousData })

export const useStaffingHospitals = (f: StaffingFilters, page: number, pageSize: number, enabled = true) =>
  useQuery({
    queryKey: queryKeys.staffingHospitals(f, page, pageSize),
    queryFn: () => fetchStaffingHospitals(f, page, pageSize),
    placeholderData: keepPreviousData,
    enabled,
  })

export const useStaffingNursingHomes = (f: StaffingFilters, page: number, pageSize: number, enabled = true) =>
  useQuery({
    queryKey: queryKeys.staffingNursingHomes(f, page, pageSize),
    queryFn: () => fetchStaffingNursingHomes(f, page, pageSize),
    placeholderData: keepPreviousData,
    enabled,
  })

export const useOwner = (pac: string) =>
  useQuery({ queryKey: queryKeys.owner(pac), queryFn: () => fetchOwner(pac), enabled: /^\d{1,10}$/.test(pac), retry: false })

export const useOwnershipPoints = (f: OwnershipFilters, enabled = true) =>
  useQuery({
    queryKey: queryKeys.ownershipPoints(f),
    queryFn: () => fetchOwnershipPoints(f),
    enabled,
    staleTime: 60 * 60 * 1000,
  })

export const useFacilitiesByOwner = (pac: string) =>
  useQuery({
    queryKey: queryKeys.facilitiesByOwner(pac),
    queryFn: () => searchFacilitiesByOwner(pac),
    enabled: /^\d{1,10}$/.test(pac),
  })

export const useFacilitySearch = (search: string, only340B = false) =>
  useQuery({
    queryKey: queryKeys.facilities(search, only340B),
    queryFn: () => searchFacilities(search, only340B),
    enabled: search.trim().length >= 2,
  })

/** Marker layers are fetched only once a visitor switches them on. */
export const useMapPoints = (layer: string, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.mapPoints(layer),
    queryFn: () => fetchMapPoints(layer),
    enabled,
    staleTime: 60 * 60 * 1000,
  })

export const useVaFacility = (id: string) =>
  useQuery({ queryKey: queryKeys.vaFacility(id), queryFn: () => fetchVaFacility(id), enabled: id !== '' })

export const useVaFacilitySearch = (search: string) =>
  useQuery({
    queryKey: queryKeys.vaFacilities(search),
    queryFn: () => searchVaFacilities(search),
    enabled: search.trim().length >= 2,
  })

export const useSupplierSearch = (s: SupplierSearch) =>
  useQuery({
    queryKey: ['equipment-supplier', 'search', s] as const,
    queryFn: () => searchSuppliers(s),
    placeholderData: keepPreviousData,
  })

export const useSupplier = (id: string) =>
  useQuery({ queryKey: ['equipment-supplier', id] as const, queryFn: () => fetchSupplier(id), enabled: id !== '' })

/** The kinds of equipment change only when CMS republishes the directory, so they are kept for the whole visit. */
export const useSupplierCategories = () =>
  useQuery({ queryKey: ['equipment-supplier', 'category'] as const, queryFn: fetchSupplierCategories, staleTime: 60 * 60 * 1000 })

/** The county summary changes only when HRSA data is reloaded, so it is kept for the whole visit. */
export const useCountySummary = () =>
  useQuery({
    queryKey: queryKeys.countySummary(),
    queryFn: fetchCountySummary,
    staleTime: 60 * 60 * 1000,
  })

export const useCountyDetail = (fips: string | null) =>
  useQuery({
    queryKey: queryKeys.countyDetail(fips ?? ''),
    queryFn: () => fetchCountyDetail(fips ?? ''),
    enabled: fips !== null,
  })

/** A code's amounts across localities. A 404 means the schedule does not price the code, which the page says in words, so it is not retried. */
export const useFeeSchedule = (code: string, year: number | null) =>
  useQuery({
    queryKey: queryKeys.feeSchedule(code, year),
    queryFn: () => fetchFeeSchedule(code, year ?? undefined),
    enabled: code.length === 5,
    staleTime: 60 * 60 * 1000,
    retry: false,
  })

export const useFeeScheduleCounties = (code: string, year: number | null, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.feeScheduleCounties(code, year),
    queryFn: () => fetchFeeScheduleCounties(code, year ?? undefined),
    enabled,
    staleTime: 60 * 60 * 1000,
  })

/** The county as a place. Missing area data is not an error for the panel, which keeps showing the designations. */
export const useAreaCounty = (fips: string | null) =>
  useQuery({
    queryKey: queryKeys.areaCounty(fips ?? ''),
    queryFn: () => fetchAreaCounty(fips ?? ''),
    enabled: fips !== null,
    staleTime: 60 * 60 * 1000,
  })

/** One field's supply for every county; changes only when the registry or the Census data is reloaded. */
export const useCountySupply = (group: string, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.countySupply(group),
    queryFn: () => fetchCountySupply(group),
    enabled,
    staleTime: 60 * 60 * 1000,
  })

export const useSupplyGroups = () =>
  useQuery({
    queryKey: ['area', 'supply-group'] as const,
    queryFn: fetchSupplyGroups,
    staleTime: 60 * 60 * 1000,
  })

/** The boundary files never change within a deployment, so they are fetched once per visit. */
export const useCountyGeo = () =>
  useQuery({
    queryKey: ['geo', 'counties'] as const,
    queryFn: fetchCountyGeo,
    staleTime: Infinity,
    retry: 1,
  })

/** Only the outlines: if they fail to load the map is drawn without them. */
export const useStateOutlines = () =>
  useQuery({
    queryKey: ['geo', 'states'] as const,
    queryFn: fetchStateOutlines,
    staleTime: Infinity,
    retry: 1,
  })

/** The record history is a decoration of the profile: a failure just hides the section. */
export const useProviderHistory = (npi: string) =>
  useQuery({ queryKey: queryKeys.history(npi), queryFn: () => fetchProviderHistory(npi), retry: false, enabled: npi !== '' })

export const useChangeFeed = (request: ChangeFeedRequest) =>
  useQuery({
    queryKey: queryKeys.changeFeed(request),
    queryFn: () => fetchChangeFeed(request),
    placeholderData: keepPreviousData,
  })

const HOUR = 60 * 60 * 1000
export const useLandingSpecialties = () =>
  useQuery({ queryKey: queryKeys.landing('specialty'), queryFn: fetchLandingSpecialties, staleTime: HOUR })
const DAY = 24 * 60 * 60 * 1000
/** The chart data of the landing pages is a daily computation: it is fetched after the page content and kept for an hour. Failures hide the chart, never the page. */
export const useSpecialtyInsights = (slug: string, state?: string) =>
  useQuery({ queryKey: queryKeys.landing('insights', 'specialty', slug, state ?? ''), queryFn: () => fetchSpecialtyInsights(slug, state), staleTime: HOUR, retry: false })
export const useLocationInsights = (state: string, city?: string) =>
  useQuery({ queryKey: queryKeys.landing('insights', 'location', state, city ?? ''), queryFn: () => fetchLocationInsights(state, city), staleTime: HOUR, retry: false })
export const useRegistryInsights = () =>
  useQuery({ queryKey: queryKeys.landing('insights', 'registry'), queryFn: fetchRegistryInsights, staleTime: HOUR, retry: false })
export const useCountyInsights = (fips: string | null) =>
  useQuery({ queryKey: queryKeys.landing('insights', 'county', fips ?? ''), queryFn: () => fetchCountyInsights(fips ?? ''), enabled: !!fips, staleTime: DAY, retry: false })
export const useFacilityClinicianSpecialties = (ccn: string, enabled = true) =>
  useQuery({ queryKey: ['facility', ccn, 'clinician-specialties'] as const, queryFn: () => fetchFacilityClinicianSpecialties(ccn), enabled: enabled && ccn !== '', staleTime: HOUR, retry: false })
export const useWeeklyChanges = () =>
  useQuery({ queryKey: ['provider', 'changes', 'weekly'] as const, queryFn: fetchWeeklyChanges, staleTime: HOUR, retry: false })
export const useLandingStates = () =>
  useQuery({ queryKey: queryKeys.landing('location'), queryFn: fetchLandingStates, staleTime: HOUR })
export const useLandingSpecialty = (slug: string) =>
  useQuery({ queryKey: queryKeys.landing('specialty', slug), queryFn: () => fetchLandingSpecialty(slug), staleTime: HOUR })
export const useLandingSpecialtyState = (slug: string, state: string) =>
  useQuery({
    queryKey: queryKeys.landing('specialty', slug, state),
    queryFn: () => fetchLandingSpecialtyState(slug, state),
    staleTime: HOUR,
  })
export const useLandingSpecialtyCity = (slug: string, state: string, city: string) =>
  useQuery({
    queryKey: queryKeys.landing('specialty', slug, state, city),
    queryFn: () => fetchLandingSpecialtyCity(slug, state, city),
    staleTime: HOUR,
  })
export const useLandingLocationState = (state: string) =>
  useQuery({
    queryKey: queryKeys.landing('location', state),
    queryFn: () => fetchLandingLocationState(state),
    staleTime: HOUR,
  })
export const useLandingLocationCity = (state: string, city: string) =>
  useQuery({
    queryKey: queryKeys.landing('location', state, city),
    queryFn: () => fetchLandingLocationCity(state, city),
    staleTime: HOUR,
  })
