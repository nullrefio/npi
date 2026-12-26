import type { jsPDF } from 'jspdf'
import type { MarketBrief } from './api'
import { formatDate } from './format'
import { MARKET_LIMIT_TEXT, marketView } from './market'
import type { MarketView, Row } from './market'
import type { LabeledValue } from './chartScale'
import { formatFull } from './chartScale'
import {
  CONTENT_W,
  FOOTER_H,
  GENERATED_BY,
  INK,
  M,
  MUTED,
  NAVY,
  PAGE_H,
  PAGE_W,
  PANEL,
  PdfPainter,
  RULE,
  SECTION_COLORS,
  TEAL,
  longDate,
} from './pdfCommon'

/**
 * The two-page market brief, built in the browser from the same `marketView` the page shows, so the PDF and the page cannot disagree. Shares its band,
 * palette, headings and footer wording with the provider PDF (`pdfCommon.ts`). jsPDF is imported on demand by the caller's dynamic import of this module.
 */

export interface MarketPdfOptions {
  /** For tests: a fixed "now". */
  now?: Date
  /** For tests: false writes uncompressed streams, so the text can be read back. */
  compress?: boolean
}

export async function buildMarketPdf(brief: MarketBrief, options: MarketPdfOptions = {}): Promise<jsPDF> {
  const { jsPDF: JsPdf } = await import('jspdf')
  const now = options.now ?? new Date()
  const view = marketView(brief)
  const doc = new JsPdf({ unit: 'pt', format: 'letter', compress: options.compress ?? true })
  doc.setProperties({
    title: `${view.heading} - market brief`,
    subject: 'NPI Data market brief',
    author: 'NPI Data',
    keywords: `${view.specialtyName}, market brief`,
  })
  new Layout(doc, brief, view, now).render()
  return doc
}

/** The file name: `market-family-medicine-ga.pdf`, `market-family-medicine-metro-12060.pdf`, `market-family-medicine-us.pdf`. */
export function marketPdfName(brief: MarketBrief): string {
  const code = brief.area.code
  const part =
    brief.area.level === 'National' ? 'us' : brief.area.level === 'State' ? (code ?? '').toLowerCase() : `${brief.area.level.toLowerCase()}-${code ?? ''}`
  return `market-${brief.specialty.slug}-${part}.pdf`
}

export async function downloadMarketPdf(brief: MarketBrief, options: MarketPdfOptions = {}): Promise<void> {
  const doc = await buildMarketPdf(brief, options)
  doc.save(marketPdfName(brief))
}

/** The source lines of the sections present, each with its as-of date when the API gave one (and `withDates`). */
export function marketSources(brief: MarketBrief, withDates = true): string[] {
  const sections = [brief.supply, brief.age, brief.pipeline, brief.demand, brief.pay, brief.medicare, brief.billing]
  const lines: string[] = []
  for (const s of sections) {
    if (!s) continue
    const asOf = withDates && 'asOf' in s && s.asOf ? `, as of ${formatDate(s.asOf)}` : ''
    const line = `${s.source}${asOf}`
    if (!lines.includes(line)) lines.push(line)
  }
  return lines
}

class Layout extends PdfPainter {
  constructor(
    doc: jsPDF,
    private readonly brief: MarketBrief,
    private readonly v: MarketView,
    now: Date,
  ) {
    super(doc, now)
  }

  render(): void {
    this.cover()
    this.tiles()
    if (this.v.supplyBars.length > 0) this.bars('Clinicians per 100,000 residents', this.v.supplyBars, (n) => n.toFixed(1))
    if (this.v.ageItems.length > 0) this.bars('Years since graduation', this.v.ageItems, formatFull, this.v.ageNote)
    this.rows('New registrations', this.v.pipelineRows)
    this.rows('Demand context', this.v.demandRows, this.v.demandNote)
    if (this.v.payBars.length > 0) this.bars('Annual pay (BLS)', this.v.payBars, (n) => `$${Math.round(n).toLocaleString('en-US')}`, this.v.payNote)
    this.rows('Medicare activity', this.v.medicareRows, this.v.medicareNote)
    this.organizations()
    this.sourcesSection()
    this.limits()
    this.footers()
  }

  private cover() {
    this.band('Market brief', 'From public CMS, Census, HRSA and BLS data')
    this.y = 130
    const lines = this.wrap(this.v.specialtyName, CONTENT_W, 22, true)
    lines.forEach((l, i) => this.text(l, M, this.y + i * 26, 22, true))
    this.y += (lines.length - 1) * 26 + 22
    const area = this.wrap(`in ${this.v.areaPhrase}`, CONTENT_W, 13, true)
    area.forEach((l, i) => this.text(l, M, this.y + i * 17, 13, true, TEAL))
    this.y += area.length * 17 + 14
  }

  private tiles() {
    const tiles = this.v.tiles
    if (tiles.length === 0) return
    const d = this.doc
    const colW = CONTENT_W / tiles.length
    const h = 66
    this.fill(PANEL)
    this.stroke(RULE)
    d.roundedRect(M, this.y, CONTENT_W, h, 10, 10, 'FD')
    tiles.forEach((t, i) => {
      const x = M + i * colW
      if (i > 0) {
        this.stroke(RULE)
        d.line(x, this.y + 12, x, this.y + h - 12)
      }
      this.text(t.value, x + 12, this.y + 28, t.value.length > 7 ? 15 : 20, true, SECTION_COLORS[(i * 2) % SECTION_COLORS.length])
      this.wrap(t.label, colW - 20, 8).slice(0, 2).forEach((l, k) => this.text(l, x + 12, this.y + 41 + k * 10, 8, false, MUTED))
      if (t.delta) this.wrap(t.delta, colW - 20, 7).slice(0, 1).forEach((l) => this.text(l, x + 12, this.y + 61, 7, false, MUTED))
    })
    this.y += h + 22
  }

  /** Horizontal bars with the value at the bar end: the PDF's version of the page's bar charts. */
  private bars(title: string, items: readonly LabeledValue[], format: (n: number) => string, note = '') {
    const noteLines = note ? this.wrap(note, CONTENT_W, 7.5) : []
    this.ensure(30 + items.length * 15 + noteLines.length * 9)
    this.heading(title)
    const labelW = 120
    const barMax = CONTENT_W - labelW - 70
    const max = Math.max(1, ...items.map((i) => i.value))
    items.forEach((it) => {
      this.text(it.label, M, this.y + 3, 8.5, false, INK)
      const w = Math.max(1, (it.value / max) * barMax)
      this.fill(TEAL)
      this.doc.roundedRect(M + labelW, this.y - 5, w, 9, 2, 2, 'F')
      this.text(format(it.value), M + labelW + w + 6, this.y + 3, 8.5, true, INK)
      this.y += 15
    })
    noteLines.forEach((l) => {
      this.text(l, M, this.y + 3, 7.5, false, MUTED)
      this.y += 9
    })
    this.y += 10
  }

  /** Label and value rows in two columns. */
  private rows(title: string, rows: Row[], note = '') {
    if (rows.length === 0) return
    const gap = 22
    const colW = (CONTENT_W - gap) / 2
    const per = Math.ceil(rows.length / 2)
    const noteLines = note ? this.wrap(note, CONTENT_W, 7.5) : []
    this.ensure(30 + per * 14 + noteLines.length * 9)
    this.heading(title)
    const top = this.y
    let bottom = top
    ;[rows.slice(0, per), rows.slice(per)].forEach((group, i) => {
      this.y = top
      group.forEach((r) => {
        const x = M + i * (colW + gap)
        const label = this.wrap(r.label, colW - 70, 8.5)
        label.forEach((l, k) => this.text(l, x, this.y + 3 + k * 10, 8.5, false, MUTED))
        this.text(r.value, x + colW, this.y + 3, 9, true, INK, { align: 'right' })
        this.y += Math.max(label.length, 1) * 10 + 4
      })
      bottom = Math.max(bottom, this.y)
    })
    this.y = bottom
    noteLines.forEach((l) => {
      this.text(l, M, this.y + 3, 7.5, false, MUTED)
      this.y += 9
    })
    this.y += 10
  }

  private organizations() {
    const orgs = this.brief.billing?.organizations ?? []
    if (orgs.length === 0) return
    this.ensure(40 + orgs.length * 13)
    this.heading('Organizations clinicians bill Medicare through')
    orgs.forEach((o, i) => {
      if (i % 2 === 0) {
        this.fill(PANEL)
        this.doc.rect(M, this.y - 7, CONTENT_W, 13, 'F')
      }
      this.text(this.v.orgBars[i].label, M + 6, this.y + 3, 8.5, false, INK)
      this.text(`${formatFull(o.clinicianCount)} clinicians`, M + CONTENT_W - 6, this.y + 3, 8.5, true, NAVY, { align: 'right' })
      this.y += 13
    })
    this.y += 8
  }

  private sourcesSection() {
    const lines = marketSources(this.brief)
    if (lines.length === 0) return
    this.ensure(30 + lines.length * 10)
    this.heading('Sources and dates')
    lines.forEach((l) => {
      this.wrap(l, CONTENT_W, 8).forEach((w) => {
        this.text(w, M, this.y + 3, 8, false, INK)
        this.y += 10
      })
    })
    this.y += 8
  }

  private limits() {
    const lines = this.wrap(MARKET_LIMIT_TEXT, CONTENT_W, 7.5)
    this.ensure(lines.length * 9 + 10)
    lines.forEach((l) => {
      this.text(l, M, this.y + 3, 7.5, false, MUTED)
      this.y += 9
    })
  }

  private footers() {
    const total = this.doc.getNumberOfPages()
    const sources = this.wrap(`Sources: ${marketSources(this.brief, false).join('; ')}.`, CONTENT_W - 130, 7)
    for (let i = 1; i <= total; i++) {
      this.doc.setPage(i)
      this.footerRule()
      this.text(`${this.v.heading}  |  Market brief`, M, PAGE_H - FOOTER_H + 14, 8, true, MUTED)
      sources.slice(0, 3).forEach((l, k) => this.text(l, M, PAGE_H - FOOTER_H + 25 + k * 9, 7, false, MUTED))
      this.text(`Page ${i} of ${total}`, PAGE_W - M, PAGE_H - FOOTER_H + 14, 8, true, MUTED, { align: 'right' })
      this.text(GENERATED_BY, PAGE_W - M, PAGE_H - FOOTER_H + 25, 8, false, MUTED, { align: 'right' })
      this.text(longDate(this.now), PAGE_W - M, PAGE_H - FOOTER_H + 36, 8, false, MUTED, { align: 'right' })
    }
  }
}
