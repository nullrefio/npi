import { describe, expect, it } from 'vitest'
import type { Provider } from './api'
import { providerView, signalLines } from './providerView'

const person = {
  npi: '1508836339',
  displayName: 'FERRONI, BRYAN R',
  entityType: 'Individual',
  isActive: true,
  firstName: 'BRYAN',
  middleName: 'R',
  lastName: 'FERRONI',
  nameSuffix: 'III',
  credential: 'M.D.',
  sex: 'Male',
  primaryTaxonomy: 'Family Medicine',
  primaryTaxonomyCode: '207Q00000X',
  practiceAddressLine1: '1 MAIN ST',
  practiceCity: 'ATLANTA',
  practiceState: 'GA',
  practicePostalCode: '303421234',
  practicePhone: '4045551212',
  practiceCountryCode: 'US',
  mailingAddressLine1: 'PO BOX 1',
  mailingCity: 'ATLANTA',
  mailingState: 'GA',
  mailingPostalCode: '30301',
  otherFirstName: 'BRYAN',
  otherLastName: 'OLD',
  otherNameType: 'FormerName',
  enumerationDate: '2006-05-23',
  lastUpdateDate: '2024-01-02',
  certificationDate: '2023-04-05',
  taxonomies: [
    {
      slot: 1,
      taxonomyCode: '207Q00000X',
      isPrimary: true,
      licenseStateCode: 'GA',
      licenseNumber: 'A1',
      displayName: 'Family Medicine',
      grouping: 'Allopathic & Osteopathic Physicians',
      classification: 'Family Medicine',
    },
    { slot: 2, taxonomyCode: '207R00000X', isPrimary: false, displayName: 'Internal Medicine' },
  ],
} as unknown as Provider

describe('providerView', () => {
  const now = new Date(2026, 9, 3)
  it('builds the hero name from parts, keeping a generational suffix upper case', () => {
    const v = providerView(person, now)
    expect(v.name).toBe('Bryan R Ferroni III')
    expect(v.credential).toBe('M.D.')
    expect(v.initials).toBe('BF')
  })
  it('shows every stored identity field that has a value', () => {
    const labels = providerView(person, now).identity.map((r) => r.label)
    expect(labels).toEqual(
      expect.arrayContaining([
        'Entity type',
        'First name',
        'Middle name',
        'Last name',
        'Name suffix',
        'Credential',
        'Sex',
        'NPI',
        'Primary specialty',
        'Primary taxonomy code',
      ]),
    )
  })
  it('formats both addresses and the phone', () => {
    const v = providerView(person, now)
    expect(v.practice.lines).toEqual(['1 Main St', 'Atlanta, GA 30342-1234'])
    expect(v.practice.phone).toBe('(404) 555-1212')
    expect(v.mailing.lines).toEqual(['Po Box 1', 'Atlanta, GA 30301'])
  })
  it('lists taxonomies with licenses, and the licensed states', () => {
    const v = providerView(person, now)
    expect(v.taxonomies).toHaveLength(2)
    expect(v.taxonomies[0]).toMatchObject({
      isPrimary: true,
      licenseState: 'GA',
      licenseNumber: 'A1',
    })
    expect(v.licensedStates).toEqual(['GA'])
    expect(v.facts.find((f) => f.label === 'Licenses on file')?.value).toBe('1')
    expect(v.facts.find((f) => f.label === 'Specialties on file')?.value).toBe('2')
  })
  it('orders the history by date and counts the years with an NPI', () => {
    const v = providerView(person, now)
    expect(v.timeline.map((e) => e.label)).toEqual([
      'NPI issued',
      'Last certified',
      'Record updated',
    ])
    expect(v.facts[0]).toMatchObject({ value: '20', unit: 'years' })
  })
  it('puts the other name under its type, and leaves the official out for a person', () => {
    const v = providerView(person, now)
    expect(v.otherNames).toEqual([{ label: 'Former name', value: 'Bryan Old' }])
    expect(v.official).toEqual([])
  })
  it('shows an organization with its authorized official and a deactivation note', () => {
    const org = {
      npi: '1003000126',
      displayName: 'ACME CLINIC',
      entityType: 'Organization',
      organizationName: 'ACME CLINIC',
      isActive: false,
      deactivationDate: '2021-03-03',
      authorizedOfficialFirstName: 'JANE',
      authorizedOfficialLastName: 'DOE',
      authorizedOfficialTitle: 'CEO',
      authorizedOfficialPhone: '4045550000',
      taxonomies: [],
    } as unknown as Provider
    const v = providerView(org, now)
    expect(v.isOrg).toBe(true)
    expect(v.name).toBe('Acme Clinic')
    expect(v.credential).toBe('')
    expect(v.official.map((r) => r.value)).toEqual(['Jane Doe', 'Ceo', '(404) 555-0000'])
    expect(v.statusNote).toBe('Deactivated Mar 3, 2021')
  })
  it('adds a foreign country code to the address', () => {
    const v = providerView({ ...person, practiceCountryCode: 'MX' } as unknown as Provider, now)
    expect(v.practice.lines[v.practice.lines.length - 1]).toBe('MX')
  })

  describe('CMS clinician sections', () => {
    const enriched = {
      ...person,
      offersTelehealth: true,
      acceptsMedicareAssignment: 'Yes',
      training: {
        medicalSchool: 'EMORY UNIVERSITY SCHOOL OF MEDICINE',
        graduationYear: 2005,
        yearsSinceGraduation: 21,
        cmsPrimarySpecialty: 'FAMILY PRACTICE',
        cmsSecondarySpecialties: 'GERIATRIC MEDICINE; SPORTS MEDICINE',
      },
      groups: [
        { groupPacId: '2222222222', groupName: 'PEACHTREE FAMILY CARE', groupMemberCount: 1200, addressLine1: '100 PEACHTREE ST', city: 'ATLANTA', state: 'GA', postalCode: '303420001', phone: '4045550100', acceptsMedicareAssignment: 'Maybe' },
        { groupPacId: null, groupName: null, acceptsMedicareAssignment: 'Unknown' },
      ],
      facilities: [
        { facilityCcn: '110001', facilityType: 'Hospital', facilityName: 'PEACHTREE GENERAL HOSPITAL', city: 'ATLANTA', state: 'GA' },
        { facilityCcn: '149999', facilityType: 'Hospital', facilityName: null, city: null, state: null },
      ],
    } as unknown as Provider

    it('turns training into rows, years included', () => {
      const v = providerView(enriched, now)
      expect(v.trainingFound).toBe(true)
      expect(v.training).toEqual([
        { label: 'Medical school', value: 'Emory University School Of Medicine' },
        { label: 'Graduated', value: '2005' },
        { label: 'Years since graduation', value: '21' },
        { label: 'Medicare specialty', value: 'Family Practice' },
        { label: 'Other Medicare specialties', value: 'Geriatric Medicine; Sports Medicine' },
      ])
    })
    it('says only what CMS states in the badges', () => {
      expect(providerView(enriched, now).clinicianBadges).toEqual(['Offers telehealth', 'Accepts Medicare assignment'])
      const unknown = { ...enriched, offersTelehealth: null, acceptsMedicareAssignment: 'Unknown' } as unknown as Provider
      expect(providerView(unknown, now).clinicianBadges).toEqual([])
      const maybe = { ...enriched, offersTelehealth: false, acceptsMedicareAssignment: 'Maybe' } as unknown as Provider
      expect(providerView(maybe, now).clinicianBadges).toEqual(['Accepts Medicare assignment case by case'])
    })
    it('shows only exclusions in effect, with OIG wording and no judgment', () => {
      const listed = {
        ...enriched,
        exclusions: [
          { exclusionTypeCode: '1128b4', exclusionTypeText: '1128(b)(4): license revocation, suspension or surrender', exclusionDate: '2024-03-12', isCurrent: true, listedGeneral: 'PHYSICIAN (MD)', listedSpecialty: 'FAMILY PRACTICE' },
          { exclusionTypeCode: '1128a1', exclusionTypeText: '1128(a)(1): conviction of program-related crimes', exclusionDate: '2019-01-01', reinstatementDate: '2023-06-01', isCurrent: false },
        ],
      } as unknown as Provider
      expect(providerView(listed, now).currentExclusions).toEqual([
        { since: 'Mar 12, 2024', authority: '1128(b)(4)', description: 'license revocation, suspension or surrender', listedAs: 'PHYSICIAN (MD), FAMILY PRACTICE' },
      ])
      expect(providerView(enriched, now).currentExclusions).toEqual([])
    })
    it('shows only current SAM entries, with SAM wording, and says Indefinite or the end date', () => {
      const listed = {
        ...enriched,
        samExclusions: [
          { samNumber: 'a', classification: 'Individual', exclusionProgram: 'Reciprocal', exclusionType: 'Prohibition/Restriction', excludingAgency: 'HHS', activeDate: '2024-03-12', isIndefinite: true, isCurrent: true },
          { samNumber: 'b', classification: 'Firm', exclusionProgram: null, exclusionType: null, excludingAgency: null, activeDate: null, terminationDate: '2030-01-01', isIndefinite: false, isCurrent: true },
          { samNumber: 'c', classification: 'Individual', excludingAgency: 'OPM', activeDate: '2019-01-01', terminationDate: '2023-06-01', isIndefinite: false, isCurrent: false },
        ],
      } as unknown as Provider
      expect(providerView(listed, now).currentSamExclusions).toEqual([
        { since: 'Mar 12, 2024', agency: 'HHS', classification: 'Individual', type: 'Prohibition/Restriction', program: 'Reciprocal', until: 'Indefinite' },
        { since: '', agency: '', classification: 'Firm', type: '', program: '', until: 'until Jan 1, 2030' },
      ])
      expect(providerView(enriched, now).currentSamExclusions).toEqual([])
    })
    it('shows only current state Medicaid entries in the state\'s words, with a link when the list is known', () => {
      const listed = {
        ...enriched,
        stateMedicaidExclusions: [
          { stateCode: 'IA', listName: 'Iowa Medicaid Sanctions List', actionText: 'Termination', effectiveDate: '2024-04-02', endDate: '2027-02-02', isCurrent: true },
          { stateCode: 'NY', listName: 'NYS Medicaid Exclusion List', actionText: null, effectiveDate: null, endDate: null, isCurrent: true },
          { stateCode: 'ZZ', listName: 'Old list', actionText: null, effectiveDate: '2018-01-05', endDate: '2023-01-05', isCurrent: false },
        ],
      } as unknown as Provider
      expect(providerView(listed, now).currentStateMedicaidExclusions).toEqual([
        { stateCode: 'IA', listName: 'Iowa Medicaid Sanctions List', action: 'Termination', since: 'Apr 2, 2024', until: 'until Feb 2, 2027', url: expect.stringContaining('hhs.iowa.gov') },
        { stateCode: 'NY', listName: 'NYS Medicaid Exclusion List', action: '', since: '', until: 'Permanent or open-ended', url: expect.stringContaining('omig.ny.gov') },
      ])
      expect(providerView(enriched, now).currentStateMedicaidExclusions).toEqual([])
    })
    it('falls back to the raw code for an authority we have no text for', () => {
      const odd = { ...enriched, exclusions: [{ exclusionTypeCode: '1128x9', exclusionTypeText: '1128x9', exclusionDate: '2024-03-12', isCurrent: true }] } as unknown as Provider
      expect(providerView(odd, now).currentExclusions[0]).toMatchObject({ authority: '1128x9', description: '', listedAs: '' })
    })
    it('says "no data" when none of the Medicare files has the NPI, never "not enrolled"', () => {
      const v = providerView({ ...enriched, medicare: null } as unknown as Provider, now).medicare
      expect(v).toEqual({
        found: false,
        lines: [],
        revocations: [],
        sources: [],
        billing: { billsThrough: [], specialties: [], locations: [], sources: [], rows: [] },
      })
    })
    it('turns the Medicare files into plain lines, each with its source', () => {
      const medicare = {
        enrolled: true,
        enrollmentStates: ['FL', 'GA'],
        enrollmentTypes: [],
        canOrderAndRefer: true,
        orderReferring: { partB: true, dme: true, homeHealth: false, powerMobility: false, hospice: false },
        optedOut: false,
        optOuts: [{ effectiveDate: '2015-01-01', endDate: '2017-01-01', isCurrent: false }],
        revoked: true,
        revocations: [{ revocationDate: '2023-03-15', reasonDescription: 'Felony conviction', reenrollmentBarEndDate: '2026-03-15' }],
      }
      const v = providerView({ ...enriched, medicare } as unknown as Provider, now).medicare
      expect(v.lines).toEqual([
        'Enrolled in Medicare in FL and GA',
        'Can order and refer Medicare services: Part B and equipment (DME)',
        'A Medicare opt-out period ended Jan 1, 2017',
      ])
      expect(v.revocations).toEqual([
        'Medicare revocation effective Mar 15, 2023; reason: Felony conviction; re-enrollment barred until Mar 15, 2026.',
      ])
      expect(v.sources).toEqual(['CmsPublicEnrollment', 'CmsOrderReferring', 'CmsOptOut', 'CmsRevoked'])
    })
    it('PPEF block: bills through (a plain link, never "employed"), specialties, locations, one source each', () => {
      const medicare = {
        enrolled: true,
        enrollmentStates: ['GA'],
        enrollmentTypes: [],
        optedOut: false,
        optOuts: [],
        revoked: false,
        revocations: [],
        billsThrough: [{ organizationNpi: '1111111112', organizationName: 'Acme Medical Group', enrollmentState: 'GA' }],
        medicareSpecialties: [
          { providerTypeCode: '14-08', providerTypeDescription: 'Internal medicine', isPrimary: true, nuccNames: ['Internal Medicine'] },
          { providerTypeCode: '14-65', providerTypeDescription: null, isPrimary: false, nuccNames: [] },
        ],
        enrollmentLocations: [{ city: 'Atlanta', state: 'GA', zip5: '30303' }, { city: null, state: 'FL', zip5: null }],
      }
      const b = providerView({ ...enriched, medicare } as unknown as Provider, now).medicare.billing
      expect(b.billsThrough).toEqual([{ npi: '1111111112', name: 'Acme Medical Group', state: 'GA', to: '/organization/1111111112' }])
      expect(b.specialties.map((s) => s.label)).toEqual(['Internal medicine', '14-65'])
      expect(b.locations).toEqual(['Atlanta, GA 30303', 'FL'])
      expect(b.sources).toEqual(['CmsPpefReassignment', 'CmsPpefSecondarySpecialty', 'CmsPpefPracticeLocation'])
      expect(b.rows.map((r) => r.label)).toEqual(['Bills Medicare through', 'Medicare specialties', 'Enrollment locations'])
      expect(b.rows[0].value).toBe('Acme Medical Group (NPI 1111111112, GA)')
      expect(JSON.stringify(b)).not.toMatch(/employ/i)
    })
    it('says a pending application is pending, names the file it came from, and shows only an upcoming revalidation date', () => {
      const medicare = {
        enrolled: false,
        enrollmentStates: [],
        enrollmentTypes: [],
        optedOut: false,
        optOuts: [],
        revoked: false,
        revocations: [],
        enrollmentPending: true,
        enrollmentPendingCategories: ['NonPhysician'],
        revalidationDueDate: '2099-06-30',
      }
      const v = providerView({ ...enriched, medicare } as unknown as Provider, now).medicare
      expect(v.lines).toEqual([
        'Listed by CMS as having an initial Medicare enrollment application pending',
        'Medicare revalidation due Jun 30, 2099',
      ])
      expect(v.sources).toEqual(['CmsPendingNonPhysician', 'CmsRevalidationDue'])
      const none = providerView({ ...enriched, medicare: { ...medicare, enrollmentPending: false, enrollmentPendingCategories: [], revalidationDueDate: null } } as unknown as Provider, now).medicare
      expect(none.found).toBe(true)
      expect(none.lines).toEqual([])
    })
    it('shows no activity section when none of the three files has the NPI', () => {
      expect(providerView({ ...enriched, practiceActivity: null } as unknown as Provider, now).activity.found).toBe(false)
    })
    it('prints activity with one year in the title, "fewer than 11" for suppressed counts and a link per code', () => {
      const practiceActivity = {
        medicare: { dataYear: 2023, beneficiaries: null, services: 1980, paymentDollars: 123457 },
        topServicesDataYear: 2023,
        topServices: [
          { rank: 1, hcpcsCode: '99213', description: 'Office visit', services: 1200, beneficiaries: 350 },
          { rank: 2, hcpcsCode: '99214', description: 'Office visit, longer', services: 600, beneficiaries: null },
        ],
        partD: { dataYear: 2023, claims: 2450, beneficiaries: 310 },
      }
      const a = providerView({ ...enriched, practiceActivity } as unknown as Provider, now).activity
      expect(a.year).toBe('2023')
      expect(a.rows).toEqual([
        { label: 'Medicare patients', value: 'fewer than 11' },
        { label: 'Medicare services', value: '1,980' },
        { label: 'Medicare payments', value: '$123,457' },
        { label: 'Part D prescription claims', value: '2,450' },
        { label: 'Part D patients', value: '310' },
      ])
      expect(a.topServices[0]).toMatchObject({ code: '99213', services: '1,200', patients: '350', to: '/search?performsHcpcsFilter=99213' })
      expect(a.topServices[1].patients).toBe('')
      expect(a.sources).toEqual(['CmsUtilizationByProvider', 'CmsPartDByProvider', 'CmsUtilizationByService'])
    })
    it('carries the Medicare rate of the practice locality on a top service, and "not priced" when there is none', () => {
      const practiceActivity = {
        medicare: null,
        topServicesDataYear: 2023,
        topServices: [
          { rank: 1, hcpcsCode: '99213', description: 'Office visit', services: 1200, beneficiaries: 350, medicareRate: { year: 2026, localityName: 'ATLANTA', nonFacilityAmount: 90, facilityAmount: 55 } },
          { rank: 2, hcpcsCode: 'G0439', description: 'Annual wellness visit', services: 180, beneficiaries: 170 },
          { rank: 3, hcpcsCode: '27447', description: 'Knee replacement', services: 5, beneficiaries: null, medicareRate: { year: 2026, localityName: 'ATLANTA', nonFacilityAmount: null, facilityAmount: 1100 } },
        ],
        partD: null,
      }
      const a = providerView({ ...enriched, practiceActivity } as unknown as Provider, now).activity
      expect(a.topServices[0].rate).toEqual({ office: '$90.00', facility: '$55.00', locality: 'ATLANTA', year: '2026' })
      expect(a.topServices[0].priceTo).toBe('/price/99213')
      expect(a.topServices[1].rate).toBeNull()
      expect(a.topServices[2].rate).toMatchObject({ office: 'Not paid', facility: '$1,100.00' })
      expect(a.sources).toContain('CmsPhysicianFeeSchedule')
    })
    it('puts the year on each row when the files are from different years', () => {
      const practiceActivity = {
        medicare: { dataYear: 2023, beneficiaries: 10, services: 1, paymentDollars: 1 },
        topServicesDataYear: null,
        topServices: [],
        partD: { dataYear: 2022, claims: 20, beneficiaries: 15 },
      }
      const a = providerView({ ...enriched, practiceActivity } as unknown as Provider, now).activity
      expect(a.year).toBe('')
      expect(a.rows.map((r) => r.label)).toContain('Part D prescription claims (2022)')
    })
    it('says an opt-out in effect plainly, with or without an end date', () => {
      const base = { enrolled: false, enrollmentStates: [], optedOut: true, revoked: false, revocations: [] }
      const withEnd = { ...base, optOuts: [{ effectiveDate: '2020-01-01', endDate: '2028-01-31', isCurrent: true }] }
      const open = { ...base, optOuts: [{ effectiveDate: '2020-01-01', isCurrent: true }] }
      expect(providerView({ ...enriched, medicare: withEnd } as unknown as Provider, now).medicare.lines).toEqual(['Opted out of Medicare until Jan 31, 2028: sees patients privately'])
      expect(providerView({ ...enriched, medicare: open } as unknown as Provider, now).medicare.lines).toEqual(['Opted out of Medicare: sees patients privately'])
    })
    it('lists groups with a link to the group, and falls back when CMS gave no group name or ID', () => {
      const { groups } = providerView(enriched, now)
      expect(groups[0]).toMatchObject({ name: 'Peachtree Family Care', members: '1,200 clinicians', phone: '(404) 555-0100', assignment: 'Accepts Medicare assignment case by case', to: '/search?groupPacId=2222222222' })
      expect(groups[0].lines).toEqual(['100 Peachtree St', 'Atlanta, GA 30342-0001'])
      expect(groups[1]).toMatchObject({ name: 'Group practice', to: '', assignment: '' })
    })
    it('links facilities to their page, naming a CCN the lookup does not know by its number', () => {
      const { facilities } = providerView(enriched, now)
      expect(facilities[0]).toMatchObject({ name: 'Peachtree General Hospital', typeLabel: 'Hospital', place: 'Atlanta, GA', to: '/facility/110001' })
      expect(facilities[1]).toMatchObject({ name: 'Facility CCN 149999', place: '' })
    })
    it('a clinician CMS has no record of has no training and nothing invented', () => {
      const v = providerView({ ...person, training: null, groups: [], facilities: [], offersTelehealth: null, acceptsMedicareAssignment: 'Unknown' } as unknown as Provider, now)
      expect(v.trainingFound).toBe(false)
      expect(v.training).toEqual([])
      expect(v.groups).toEqual([])
      expect(v.facilities).toEqual([])
      expect(v.clinicianBadges).toEqual([])
    })
    it('a record without the new fields at all (an older API) still builds', () => {
      expect(providerView(person, now).trainingFound).toBe(false)
    })
  })

  describe('VA facilities nearby', () => {
    const ctx = { countyFips: '13121', countyName: 'Fulton County', vaFacilitiesWithin25Miles: 2 }
    it('states the count, and a known zero is shown as zero', () => {
      expect(providerView({ ...person, areaContext: ctx } as unknown as Provider, now).area.va).toBe('VA medical facilities within 25 miles: 2')
      expect(providerView({ ...person, areaContext: { ...ctx, vaFacilitiesWithin25Miles: 0 } } as unknown as Provider, now).area.va).toBe('VA medical facilities within 25 miles: 0')
    })
    it('says nothing when the count is unknown: no VA data or no ZIP location is not zero', () => {
      expect(providerView({ ...person, areaContext: { ...ctx, vaFacilitiesWithin25Miles: null } } as unknown as Provider, now).area.va).toBe('')
      expect(providerView({ ...person, areaContext: { countyFips: '13121' } } as unknown as Provider, now).area.va).toBe('')
    })
  })

  describe('MIPS scores (X8)', () => {
    const scores = [
      { performanceYear: 2024, reportingSource: 'individual', orgPacId: null, finalScore: 87.2722, qualityScore: 85.8708, promotingInteroperabilityScore: null, improvementActivitiesScore: 40, costScore: 76.4128 },
      { performanceYear: 2024, reportingSource: 'group', orgPacId: '0042100513', finalScore: 0, qualityScore: null, promotingInteroperabilityScore: null, improvementActivitiesScore: null, costScore: null },
    ]
    it('lists one row per source, leaves out missing category scores and shows a real zero', () => {
      const m = providerView({ ...person, mipsScores: scores } as unknown as Provider, now).mips
      expect(m.found).toBe(true)
      expect(m.year).toBe('2024')
      expect(m.rows[0]).toEqual({ label: 'Individual score', value: 'final score 87.2722; quality 85.8708, improvement activities 40, cost 76.4128' })
      expect(m.rows[1]).toEqual({ label: 'Group score (PAC ID 0042100513)', value: 'final score 0' })
    })
    it('shows no section when the clinician is not in the file', () => {
      expect(providerView({ ...person, mipsScores: null } as unknown as Provider, now).mips.found).toBe(false)
      expect(providerView(person, now).mips.found).toBe(false)
    })
  })

  describe('Opioid treatment program (X6)', () => {
    const medicare = { enrolled: false, enrollmentStates: [], enrollmentTypes: [], optedOut: false, optOuts: [], revoked: false, revocations: [], enrollmentPending: false, enrollmentPendingCategories: [], opioidTreatmentProgramSince: '2018-01-15' }
    it('states since when the program is enrolled, and names the source', () => {
      const m = providerView({ ...person, medicare } as unknown as Provider, now).medicare
      expect(m.lines.some((l) => l.startsWith('Medicare-enrolled Opioid Treatment Program since '))).toBe(true)
      expect(m.sources).toContain('CmsOtpProviders')
    })
    it('says nothing when the file does not list the provider', () => {
      const m = providerView({ ...person, medicare: { ...medicare, opioidTreatmentProgramSince: null } } as unknown as Provider, now).medicare
      expect(m.lines.some((l) => l.includes('Opioid Treatment Program'))).toBe(false)
      expect(m.sources).not.toContain('CmsOtpProviders')
    })
  })

  describe('HRSA MUA/P and health centers (X7.2)', () => {
    const ctx = {
      countyFips: '13121',
      countyName: 'Fulton County',
      underservedAreas: [
        { designationId: '00871', name: 'Fulton County MUA', designationType: 'Mua', status: 'Designated', score: 55.2, isRural: false },
        { designationId: '00872', name: 'Low Income - Fulton', designationType: 'Mup', status: 'Designated', score: null, isRural: true },
      ],
      healthCenterSitesWithin10Miles: 2,
    }
    it('says "practices in a county with", never "in an underserved area"', () => {
      const a = providerView({ ...person, areaContext: ctx } as unknown as Provider, now).area
      expect(a.underservedHeadline).toBe('Practices in a county with a medically underserved area designation')
      expect(a.underserved).toEqual([
        'Fulton County MUA (medically underserved area, index of medical underservice 55.2)',
        'Low Income - Fulton (medically underserved population, rural)',
      ])
    })
    it('counts health center sites, and a known zero is shown as zero', () => {
      expect(providerView({ ...person, areaContext: ctx } as unknown as Provider, now).area.healthCenters).toBe('Health center sites within 10 miles: 2')
      expect(providerView({ ...person, areaContext: { ...ctx, healthCenterSitesWithin10Miles: 0 } } as unknown as Provider, now).area.healthCenters).toBe('Health center sites within 10 miles: 0')
    })
    it('says nothing when there is no designation or the count is unknown', () => {
      const a = providerView({ ...person, areaContext: { countyFips: '13121' } } as unknown as Provider, now).area
      expect(a.underservedHeadline).toBe('')
      expect(a.underserved).toEqual([])
      expect(a.healthCenters).toBe('')
    })
  })

  describe('HRSA shortage designations', () => {
    const areas = [
      { hpsaId: '1', discipline: 'PrimaryCare', designationType: 'Geographic', status: 'Designated', score: 17, name: 'Fulton County' },
      { hpsaId: '2', discipline: 'PrimaryCare', designationType: 'Population', status: 'ProposedForWithdrawal', score: null, name: 'Low Income - Fulton' },
      { hpsaId: '3', discipline: 'MentalHealth', designationType: 'Geographic', status: 'Designated', score: 12, name: 'Fulton County' },
    ]
    it('says "practices in a county with", one headline per discipline, never "in a shortage area"', () => {
      const s = providerView({ ...person, shortageAreas: areas } as unknown as Provider, now).shortage
      expect(s.found).toBe(true)
      expect(s.items.map((i) => i.headline)).toEqual([
        'Practices in a county with a primary care shortage designation',
        'Practices in a county with a mental health shortage designation',
      ])
      expect(s.items[0].details).toEqual([
        'Fulton County (geographic designation, HRSA score 17)',
        'Low Income - Fulton (population group designation, proposed for withdrawal)',
      ])
    })
    it('shows nothing when there are none or the API sends none: absence says nothing about the area', () => {
      expect(providerView({ ...person, shortageAreas: null } as unknown as Provider, now).shortage.found).toBe(false)
      expect(providerView(person, now).shortage.found).toBe(false)
    })
  })

  describe('Open Payments', () => {
    const payments = [
      { category: 'General', programYear: 2024, totalDollars: 1121, paymentCount: 3, topNatureOfPayment: 'Consulting Fee' },
      { category: 'Research', programYear: 2024, totalDollars: -5, paymentCount: 1, topNatureOfPayment: null },
    ]
    it('prints totals per category with one year in the title, never a rank or a comparison', () => {
      const v = providerView({ ...person, industryPayments: payments } as unknown as Provider, now).payments
      expect(v.found).toBe(true)
      expect(v.year).toBe('2024')
      expect(v.rows).toEqual([
        { label: 'General payments', value: '$1,121 in 3 payments; largest: Consulting Fee' },
        { label: 'Research payments', value: '-$5 in 1 payment' },
      ])
    })
    it('tags each row with its year when the categories differ', () => {
      const v = providerView({ ...person, industryPayments: [payments[0], { ...payments[1], programYear: 2023 }] } as unknown as Provider, now).payments
      expect(v.year).toBe('')
      expect(v.rows.map((r) => r.label)).toEqual(['General payments (2024)', 'Research payments (2023)'])
    })
    it('shows no section when the NPI is in none of the files: absence says nothing about payments', () => {
      expect(providerView({ ...person, industryPayments: null } as unknown as Provider, now).payments.found).toBe(false)
      expect(providerView(person, now).payments.found).toBe(false)
    })
  })

  describe('state board licenses', () => {
    const withBoard = (stateLicenses: unknown) =>
      providerView(
        {
          ...person,
          taxonomies: [
            { slot: 1, taxonomyCode: '207Q00000X', isPrimary: true, licenseStateCode: 'TX', licenseNumber: '50505' },
            { slot: 2, taxonomyCode: '207Q00000X', isPrimary: false, licenseStateCode: 'GA', licenseNumber: 'A1' },
          ],
          stateLicenses,
        } as unknown as Provider,
        now,
      ).taxonomies
    it('prints the board status and expiry in the board’s words and flags a public action only when the board does', () => {
      const t = withBoard([
        {
          licenseStateCode: 'TX', licenseNumber: '50505', found: true, board: 'Texas Medical Board',
          licenseType: 'Physician and Surgeon', status: 'Active', expirationDate: '2027-06-30',
          hasPublicDiscipline: true, disciplineSummary: 'Board order: reprimand',
        },
      ])
      expect(t[0].board?.summary).toBe('Texas Medical Board: Physician and Surgeon, Active, expires Jun 30, 2027')
      expect(t[0].board?.hasDiscipline).toBe(true)
      expect(t[0].board?.disciplineText).toBe('Board order: reprimand')
      expect(t[0].board?.kind).toBe('StateBoardTx')
      expect(t[1].board).toBeNull()
    })
    it('a Washington license links to the Department of Health with the Department\'s own words', () => {
      const t = providerView(
        {
          ...person,
          taxonomies: [{ slot: 1, taxonomyCode: '225100000X', isPrimary: true, licenseStateCode: 'WA', licenseNumber: 'PT00174894' }],
          stateLicenses: [
            {
              licenseStateCode: 'WA', licenseNumber: 'PT00174894', found: true, board: 'Washington State Department of Health',
              licenseType: 'Physical Therapist License', status: 'Active', expirationDate: '2027-01-15', hasPublicDiscipline: false,
            },
          ],
        } as unknown as Provider,
        now,
      ).taxonomies
      expect(t[0].board?.summary).toBe('Washington State Department of Health: Physical Therapist License, Active, expires Jan 15, 2027')
      expect(t[0].board?.kind).toBe('StateBoardWa')
      expect(t[0].board?.hasDiscipline).toBe(false)
    })
    it('a Delaware license links to the Division with the Division\'s own words', () => {
      const t = providerView(
        {
          ...person,
          taxonomies: [{ slot: 1, taxonomyCode: '207Q00000X', isPrimary: true, licenseStateCode: 'DE', licenseNumber: 'C5-0011425' }],
          stateLicenses: [
            { licenseStateCode: 'DE', licenseNumber: 'C5-0011425', found: true, board: 'Medical Practice', licenseType: 'Physician M.D.', status: 'Active', expirationDate: '2027-03-31', hasPublicDiscipline: null },
          ],
        } as unknown as Provider,
        now,
      ).taxonomies
      expect(t[0].board?.kind).toBe('StateBoardDe')
      expect(t[0].board?.hasDiscipline).toBe(false)
      expect(t[0].board?.summary).toBe('Medical Practice: Physician M.D., Active, expires Mar 31, 2027')
    })
    it('a null discipline flag is not a clean record: it shows no discipline line at all', () => {
      const t = withBoard([
        { licenseStateCode: 'TX', licenseNumber: '50505', found: true, licenseType: 'Physician and Surgeon', status: 'Active', hasPublicDiscipline: null },
      ])
      expect(t[0].board?.hasDiscipline).toBe(false)
      expect(t[0].board?.summary).toBe('Texas Medical Board: Physician and Surgeon, Active')
    })
    it('a number the board does not have is "not found", never "invalid"', () => {
      const t = withBoard([{ licenseStateCode: 'TX', licenseNumber: '50505', found: false }])
      expect(t[0].board?.found).toBe(false)
      expect(t[0].board?.summary).toMatch(/^Not found in TX board data/)
      expect(t[0].board?.summary).toContain('does not mean the license is invalid')
    })
    it('shows nothing for a state with no board entry or an older API', () => {
      expect(withBoard(null)[0].board).toBeNull()
      expect(withBoard(undefined)[0].board).toBeNull()
    })
  })
})

describe('providerView address suppression (W-D9)', () => {
  const now = new Date(2026, 9, 3)
  const suppressed = (over: Record<string, unknown>) => ({ ...person, ...over }) as unknown as Provider

  it('does not mark a normal provider as withheld', () => {
    const v = providerView(person, now)
    expect(v.practice.withheld).toBe(false)
    expect(v.mailing.withheld).toBe(false)
  })
  it('marks a withheld practice street, keeps city, state and ZIP, and leaves the mailing address alone', () => {
    const v = providerView(
      suppressed({ addressSuppressed: true, practiceAddressLine1: null, practicePostalCode: '30342' }),
      now,
    )
    expect(v.practice.withheld).toBe(true)
    expect(v.practice.lines.join(' ')).toContain('30342')
    expect(v.practice.lines.join(' ')).not.toContain('3034212')
    expect(v.practice.lines.join(' ')).not.toContain('MAIN')
    expect(v.mailing.withheld).toBe(false)
    expect(v.mailing.lines.join(' ')).toMatch(/po box/i)
  })
  it('marks a withheld mailing street only', () => {
    const v = providerView(suppressed({ addressSuppressed: true, mailingAddressLine1: null }), now)
    expect(v.mailing.withheld).toBe(true)
    expect(v.practice.withheld).toBe(false)
  })

  it('shows secondary locations, additional organization names and endpoints as published', () => {
    const v = providerView(
      {
        ...person,
        entityType: 'Organization',
        organizationName: 'GENERAL HOSPITAL',
        secondaryLocations: [
          { addressLine1: '2 SIDE ST', city: 'AUSTIN', state: 'TX', postalCode: '787010001', phone: '5125550199', phoneExtension: '12' },
        ],
        otherOrganizationNames: [{ name: 'GRADY CAMPUS', nameType: 'DoingBusinessAs' }],
        endpoints: [
          { endpointType: 'DIRECT', endpointTypeDescription: 'Direct Messaging Address', endpoint: 'a@b.example', useDescription: 'Other', isAffiliated: true, affiliationName: 'ALLIANCE' },
        ],
      } as Provider,
      now,
    )
    expect(v.secondaryLocations).toHaveLength(1)
    expect(v.secondaryLocations[0].lines.join(' ')).toMatch(/2 SIDE ST|2 Side St/i)
    expect(v.secondaryLocations[0].phone).toContain('ext. 12')
    expect(v.otherNames).toContainEqual({ label: 'Doing business as', value: 'GRADY CAMPUS' })
    expect(v.endpoints[0].typeLabel).toBe('Direct Messaging Address')
    expect(v.endpoints[0].value).toBe('a@b.example')
    expect(v.endpoints[0].details).toContain('Affiliated with ALLIANCE')
  })

  it('has empty lists when the API sends none', () => {
    const v = providerView(person as Provider, now)
    expect(v.secondaryLocations).toEqual([])
    expect(v.endpoints).toEqual([])
  })
})

describe('providerView signals (executive release V6)', () => {
  it('has no lines without a signals section', () => {
    expect(providerView(person, new Date(2026, 9, 3)).signals).toEqual([])
    expect(signalLines(null)).toEqual([])
  })
  it('states each count and date, and leaves a missing fact out', () => {
    expect(signalLines({ licenseStateCount: 3, latestOutOfStateLicenseState: 'WA', latestOutOfStateLicenseIssueDate: '2026-10-09', billingOrganizationCount: 2 })).toEqual([
      'Licensed in 3 states',
      'Most recent license outside the practice state: WA, issued Oct 9, 2026',
      'Bills Medicare through 2 organizations (where payments go, not who employs)',
    ])
    expect(signalLines({ licenseStateCount: 1, billingOrganizationCount: 0 })).toEqual(['Licensed in 1 state'])
  })
  it('reaches the view from the provider', () => {
    const v = providerView({ ...person, signals: { licenseStateCount: 2, billingOrganizationCount: 1 } } as unknown as Provider, new Date(2026, 9, 3))
    expect(v.signals).toHaveLength(2)
  })
})
