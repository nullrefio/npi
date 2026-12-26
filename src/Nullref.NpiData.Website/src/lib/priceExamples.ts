/**
 * Common services a visitor can open without knowing a code. The names are our own plain-language labels (CPT descriptions belong to the AMA
 * and are not used); `words` are extra things a person might type. A code the schedule does not price in a year still opens its page, which
 * says so.
 */
export interface PriceExample {
  code: string
  name: string
  words?: string
}

export interface PriceExampleGroup {
  id: string
  title: string
  items: readonly PriceExample[]
}

/** The few services shown with live amounts on the empty page. */
export const FEATURED_CODES: readonly string[] = ['99213', '99214', '93000', '71046', '45378', '90837']

export const PRICE_EXAMPLE_GROUPS: readonly PriceExampleGroup[] = [
  {
    id: 'visits',
    title: 'Doctor visits',
    items: [
      { code: '99213', name: 'Office visit, established patient (moderate)', words: 'checkup follow-up appointment' },
      { code: '99214', name: 'Office visit, established patient (longer)', words: 'checkup follow-up appointment' },
      { code: '99215', name: 'Office visit, established patient (most complex)', words: 'checkup follow-up appointment' },
      { code: '99203', name: 'Office visit, new patient (moderate)', words: 'first appointment' },
      { code: '99204', name: 'Office visit, new patient (longer)', words: 'first appointment' },
      { code: '99283', name: 'Emergency department visit (moderate)', words: 'er emergency room' },
      { code: '99284', name: 'Emergency department visit (high)', words: 'er emergency room' },
      { code: '99223', name: 'First hospital day, inpatient admission', words: 'hospital stay admission' },
      { code: '99232', name: 'Hospital follow-up visit', words: 'hospital stay rounds' },
    ],
  },
  {
    id: 'preventive',
    title: 'Checkups and screening',
    items: [
      { code: 'G0438', name: 'Medicare annual wellness visit, first', words: 'physical' },
      { code: 'G0439', name: 'Medicare annual wellness visit, later years', words: 'physical' },
      { code: '99395', name: 'Preventive checkup, ages 18 to 39', words: 'physical wellness' },
      { code: '99396', name: 'Preventive checkup, ages 40 to 64', words: 'physical wellness' },
      { code: '77067', name: 'Screening mammogram', words: 'breast cancer imaging' },
      { code: 'G0121', name: 'Screening colonoscopy, average risk', words: 'colon cancer' },
    ],
  },
  {
    id: 'tests',
    title: 'Imaging and heart tests',
    items: [
      { code: '93000', name: 'Electrocardiogram (ECG)', words: 'ekg heart tracing' },
      { code: '93306', name: 'Echocardiogram with Doppler', words: 'heart ultrasound echo' },
      { code: '71046', name: 'Chest X-ray, two views', words: 'xray lungs' },
      { code: '72148', name: 'MRI of the lower spine, no contrast', words: 'back mri' },
      { code: '70553', name: 'MRI of the brain, without and with contrast', words: 'head mri' },
      { code: '74177', name: 'CT of abdomen and pelvis, with contrast', words: 'ct scan cat scan' },
    ],
  },
  {
    id: 'mental',
    title: 'Mental health and therapy',
    items: [
      { code: '90791', name: 'Psychiatric diagnostic evaluation', words: 'psychiatry intake' },
      { code: '90834', name: 'Psychotherapy, 45 minutes', words: 'counseling talk therapy' },
      { code: '90837', name: 'Psychotherapy, 60 minutes', words: 'counseling talk therapy' },
      { code: '97110', name: 'Therapeutic exercise, 15 minutes', words: 'physical therapy pt rehab' },
      { code: '97161', name: 'Physical therapy evaluation, low complexity', words: 'pt rehab' },
    ],
  },
  {
    id: 'procedures',
    title: 'Procedures and surgery',
    items: [
      { code: '45378', name: 'Colonoscopy, diagnostic', words: 'colon scope gi' },
      { code: '45380', name: 'Colonoscopy with biopsy', words: 'colon scope gi' },
      { code: '66984', name: 'Cataract surgery with lens implant', words: 'eye ophthalmology' },
      { code: '20610', name: 'Large joint injection or aspiration', words: 'knee shoulder shot cortisone' },
      { code: '29881', name: 'Knee arthroscopy with meniscus repair or removal', words: 'orthopedic scope' },
      { code: '27447', name: 'Total knee replacement', words: 'orthopedic surgery arthroplasty' },
      { code: '17000', name: 'Destruction of a precancerous skin lesion', words: 'dermatology freezing' },
    ],
  },
]

export const ALL_PRICE_EXAMPLES: readonly PriceExample[] = PRICE_EXAMPLE_GROUPS.flatMap((g) => g.items)

/** The services whose name, code or search words contain every word typed; all of them when nothing is typed. */
export function searchExamples(text: string): PriceExample[] {
  const terms = text.toLowerCase().split(/\s+/).filter(Boolean)
  if (terms.length === 0) return [...ALL_PRICE_EXAMPLES]
  return ALL_PRICE_EXAMPLES.filter((x) => {
    const hay = `${x.code} ${x.name} ${x.words ?? ''}`.toLowerCase()
    return terms.every((t) => hay.includes(t))
  })
}
