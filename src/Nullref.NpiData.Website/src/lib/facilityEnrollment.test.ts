import { describe, expect, it } from 'vitest'
import type { Facility } from './api'
import { enrollmentView, ownerFlags, ownershipPercent, roleLabel } from './facilityEnrollment'

type Enrollment = NonNullable<Facility['enrollment']>

function owner(over: Partial<Enrollment['owners'][number]>): Enrollment['owners'][number] {
  return {
    ownerPacId: '0100000001',
    ownerType: 'Organization',
    ownerName: 'FIXTURE HEALTH HOLDINGS LLC',
    roleCode: '34',
    role: '5% OR GREATER DIRECT OWNERSHIP INTEREST',
    otherEnrollmentCount: 0,
    ...over,
  } as Enrollment['owners'][number]
}

function facility(owners: Enrollment['owners']): Pick<Facility, 'enrollment'> {
  return {
    enrollment: {
      enrollmentId: 'O20200101000001',
      facilityType: 'Hospital',
      npi: '1000000008',
      hasProviderProfile: true,
      pacId: '5000000001',
      organizationName: 'PEACHTREE GENERAL HOSPITAL LLC',
      doingBusinessAs: 'PEACHTREE GENERAL HOSPITAL',
      organizationStructure: 'LLC',
      enrollmentState: 'GA',
      owners,
    },
  } as Pick<Facility, 'enrollment'>
}

describe('enrollmentView', () => {
  it('is not found when CMS lists no enrollment for the CCN', () => {
    expect(enrollmentView({ enrollment: null }).found).toBe(false)
    expect(enrollmentView(undefined).found).toBe(false)
    expect(enrollmentView({}).found).toBe(false)
  })

  it('splits financial interests from officers, directors and managers, keeping the server order', () => {
    const view = enrollmentView(
      facility([
        owner({ ownershipPercent: 60 }),
        owner({ ownerPacId: '0100000002', ownerName: 'FIXTURE CAPITAL PARTNERS LP', roleCode: '35', role: '5% OR GREATER INDIRECT OWNERSHIP INTEREST', ownershipPercent: 40 }),
        owner({ ownerPacId: '0100000010', ownerType: 'Individual', ownerName: 'JANE Q DOE', ownerTitle: 'CHAIR OF THE BOARD', roleCode: '41', role: 'CORPORATE DIRECTOR' }),
        owner({ ownerPacId: '0100000011', ownerType: 'Individual', ownerName: null, roleCode: '43', role: 'OPERATIONAL/MANAGERIAL CONTROL' }),
      ]),
    )

    expect(view.found).toBe(true)
    expect(view.organizationName).toBe('Peachtree General Hospital Llc')
    expect(view.structure).toBe('LLC')
    expect(view.interests.map((x) => x.percent)).toEqual(['60%', '40%'])
    expect(view.control.map((x) => x.name)).toEqual(['Jane Q Doe', 'Name not published by CMS'])
    expect(view.control[0].title).toBe('Chair Of The Board')
    expect(view.control[1].hasName).toBe(false)
    expect(view.npi).toBe('1000000008')
    expect(view.hasProfile).toBe(true)
  })

  it('never turns a missing percentage into 0%', () => {
    const view = enrollmentView(facility([owner({ roleCode: '85', role: 'DIRECT OWNERSHIP INTEREST', ownershipPercent: null })]))

    expect(view.interests[0].percent).toBe('')
  })

  it('carries the count of other enrollments of an owner', () => {
    const view = enrollmentView(facility([owner({ otherEnrollmentCount: 3 })]))

    expect(view.interests[0].otherCount).toBe(3)
    expect(view.interests[0].pac).toBe('0100000001')
  })
})

describe('ownershipPercent', () => {
  it.each([
    [60, '60%'],
    [33.33, '33.33%'],
    [7.7, '7.7%'],
    [100, '100%'],
    [0, '0%'],
    [null, ''],
    [undefined, ''],
  ])('%s is %s', (value, expected) => expect(ownershipPercent(value)).toBe(expected))
})

describe('roleLabel', () => {
  it('reads as a sentence and keeps acronyms in capitals', () => {
    expect(roleLabel('5% OR GREATER DIRECT OWNERSHIP INTEREST')).toBe('5% or greater direct ownership interest')
    expect(roleLabel('W-2 MANAGING EMPLOYEE')).toBe('W-2 managing employee')
    expect(roleLabel('ADP OF THE SNF')).toBe('ADP of the SNF')
  })
})

describe('ownerFlags', () => {
  it('lists only what CMS answered yes to, so a person (all null) and a "no" show nothing', () => {
    expect(ownerFlags({})).toEqual([])
    expect(ownerFlags({ isHoldingCompany: false, isPrivateEquity: false, isForProfit: false, isNonProfit: false, isReit: false })).toEqual([])
    expect(ownerFlags({ isPrivateEquity: true, isHoldingCompany: true, isForProfit: true })).toEqual(['Private equity company', 'Holding company', 'For profit'])
  })
})
