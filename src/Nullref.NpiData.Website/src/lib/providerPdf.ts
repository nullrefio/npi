import type { jsPDF } from 'jspdf'
import type { Provider } from './api'
import { formatDate } from './format'
import { providerView } from './providerView'
import type { ProviderView, Row } from './providerView'

/**
 * A formatted, printable profile of one provider, built in the browser from the same
 * `providerView` the detail page shows. jsPDF is imported on demand by the caller's dynamic import
 * of this module, so it never weighs on the main bundle.
 */

// Page geometry, US Letter in points.
const PAGE_W = 612
const PAGE_H = 792
const M = 44
const CONTENT_W = PAGE_W - M * 2
const FOOTER_H = 54

type Rgb = [number, number, number]
// Navy, teal and ink: the Clinical palette (jsPDF cannot read CSS variables, so keep in step with src/index.css).
const INK: Rgb = [14, 27, 44]
const MUTED: Rgb = [71, 85, 105]
const RULE: Rgb = [222, 229, 238]
const PANEL: Rgb = [243, 246, 250]
const NAVY: Rgb = [11, 37, 69]
const TEAL: Rgb = [10, 110, 143]
const GREEN: Rgb = [21, 128, 61]
const GREEN_SOFT: Rgb = [220, 240, 228]
const RED: Rgb = [192, 20, 60]
const RED_SOFT: Rgb = [252, 232, 238]
const WHITE: Rgb = [255, 255, 255]
const ON_NAVY_MUTED: Rgb = [203, 216, 232]
const SECTION_COLORS: Rgb[] = [TEAL, NAVY, TEAL, NAVY, TEAL, NAVY]

/** jsPDF's built-in fonts only cover WinAnsi; anything else becomes a plain approximation. */
export function pdfSafe(value: string): string {
  return value
    .replace(/[‘’]/g, "'")
    .replace(/[“”]/g, '"')
    .replace(/[–—]/g, '-')
    .replace(/›/g, '>')
    .replace(/…/g, '...')
    .normalize('NFKD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/[^\x20-\x7e\xa0-\xff]/g, '?')
}

export interface PdfOptions {
  /** ISO timestamp of the registry load the data came from, shown in the footer. */
  dataAsOf?: string
  /** For tests: fixed "now". */
  now?: Date
}

export async function buildProviderPdf(p: Provider, options: PdfOptions = {}): Promise<jsPDF> {
  const { jsPDF: JsPdf } = await import('jspdf')
  const now = options.now ?? new Date()
  const view = providerView(p, now)
  const doc = new JsPdf({ unit: 'pt', format: 'letter', compress: true })
  doc.setProperties({
    title: `${view.name || p.npi} - NPI ${p.npi}`,
    subject: 'NPI provider profile',
    author: 'NPI Data',
    keywords: `NPI, ${p.npi}`,
  })
  new Layout(doc, view, options.dataAsOf ?? '', now).render()
  return doc
}

export async function downloadProviderPdf(p: Provider, options: PdfOptions = {}): Promise<void> {
  const doc = await buildProviderPdf(p, options)
  doc.save(`NPI-${p.npi}.pdf`)
}

class Layout {
  private y = 0
  private sectionIndex = 0

  constructor(
    private readonly doc: jsPDF,
    private readonly v: ProviderView,
    private readonly dataAsOf: string,
    private readonly now: Date,
  ) {}

  render(): void {
    this.cover()
    this.facts()
    this.twoColumn(
      'Practice location',
      this.addressRows(this.v.practice),
      'Mailing address',
      this.addressRows(this.v.mailing),
    )
    const onCover = new Set(['Legal name', 'Legal business name', 'NPI'])
    this.rowsSection(
      this.v.isOrg ? 'Organization details' : 'Identity',
      this.v.identity.filter((r) => !onCover.has(r.label)),
      2,
    )
    if (this.v.otherNames.length > 0) this.rowsSection('Other names', this.v.otherNames, 2)
    if (this.v.official.length > 0) this.rowsSection('Authorized official', this.v.official, 2)
    this.rowsSection('Medicare billing', this.v.medicare.billing.rows, 1)
    this.taxonomies()
    this.timeline()
    this.footers()
  }

  // ----- drawing helpers -----

  private fill(c: Rgb) {
    this.doc.setFillColor(c[0], c[1], c[2])
  }
  private stroke(c: Rgb) {
    this.doc.setDrawColor(c[0], c[1], c[2])
  }
  private ink(c: Rgb) {
    this.doc.setTextColor(c[0], c[1], c[2])
  }
  private text(
    value: string,
    x: number,
    y: number,
    size: number,
    bold = false,
    color: Rgb = INK,
    opts?: { align?: 'left' | 'right' | 'center' },
  ) {
    this.doc.setFont('helvetica', bold ? 'bold' : 'normal')
    this.doc.setFontSize(size)
    this.ink(color)
    this.doc.text(pdfSafe(value), x, y, opts)
  }
  private wrap(value: string, width: number, size: number, bold = false): string[] {
    this.doc.setFont('helvetica', bold ? 'bold' : 'normal')
    this.doc.setFontSize(size)
    return this.doc.splitTextToSize(pdfSafe(value), width) as string[]
  }

  private ensure(height: number) {
    if (this.y + height <= PAGE_H - FOOTER_H - 4) return
    this.doc.addPage()
    this.y = M
  }

  // ----- sections -----

  private cover() {
    const d = this.doc
    // Navy band with a teal rule: the site's brand, in print.
    this.fill(NAVY)
    d.rect(0, 0, PAGE_W, 92, 'F')
    this.fill(TEAL)
    d.rect(0, 92, PAGE_W, 4, 'F')
    this.fill(WHITE)
    d.roundedRect(M, 28, 34, 34, 8, 8, 'F')
    this.text('N', M + 17, 51, 16, true, NAVY, { align: 'center' })
    this.text('NPI Data', M + 46, 43, 15, true, WHITE)
    this.text('Provider profile', M + 46, 58, 9.5, false, ON_NAVY_MUTED)
    this.text(this.longDate(this.now), PAGE_W - M, 43, 9, false, ON_NAVY_MUTED, {
      align: 'right',
    })
    this.text('From the CMS NPPES registry and other public data', PAGE_W - M, 58, 9, false, ON_NAVY_MUTED, {
      align: 'right',
    })

    // Name block
    this.y = 130
    const nameLines = this.wrap(this.v.name || this.v.npi, CONTENT_W - 170, 24, true)
    nameLines.forEach((line, i) => this.text(line, M, this.y + i * 28, 24, true))
    let y = this.y + (nameLines.length - 1) * 28
    if (this.v.credential) this.text(this.v.credential, M, y + 20, 13, true, TEAL)
    y += this.v.credential ? 38 : 20
    if (this.v.specialty) {
      this.wrap(this.v.specialty, CONTENT_W - 170, 12, true).forEach((l, i) =>
        this.text(l, M, y + i * 15, 12, true, NAVY),
      )
      y += 18
    }

    // Status pill
    const pill = this.v.isActive ? 'ACTIVE' : (this.v.statusNote || 'DEACTIVATED').toUpperCase()
    d.setFont('helvetica', 'bold')
    d.setFontSize(8.5)
    const pillW = d.getTextWidth(pill) + 22
    this.fill(this.v.isActive ? GREEN_SOFT : RED_SOFT)
    d.roundedRect(M, y + 2, pillW, 18, 9, 9, 'F')
    this.text(pill, M + pillW / 2, y + 14, 8.5, true, this.v.isActive ? GREEN : RED, {
      align: 'center',
    })
    this.text(
      this.v.isOrg ? 'ORGANIZATION' : 'INDIVIDUAL',
      M + pillW + 10,
      y + 14,
      8.5,
      true,
      MUTED,
    )

    // NPI card
    const cardX = PAGE_W - M - 150
    this.fill(PANEL)
    this.stroke(RULE)
    d.roundedRect(cardX, 118, 150, 70, 10, 10, 'FD')
    this.text('NATIONAL PROVIDER ID', cardX + 75, 136, 7.5, true, MUTED, { align: 'center' })
    this.text(this.v.npi, cardX + 75, 166, 21, true, INK, { align: 'center' })
    this.y = Math.max(y + 30, 196)
  }

  private facts() {
    const facts = this.v.facts
    if (facts.length === 0) return
    const d = this.doc
    const colW = CONTENT_W / facts.length
    const h = 58
    this.ensure(h + 14)
    this.fill(PANEL)
    this.stroke(RULE)
    d.roundedRect(M, this.y, CONTENT_W, h, 10, 10, 'FD')
    facts.forEach((f, i) => {
      const x = M + i * colW
      if (i > 0) {
        this.stroke(RULE)
        d.setLineDashPattern([1.5, 2.5], 0)
        d.line(x, this.y + 12, x, this.y + h - 12)
        d.setLineDashPattern([], 0)
      }
      const c = SECTION_COLORS[(i * 2) % SECTION_COLORS.length]
      const value = f.unit ? `${f.value} ${f.unit}` : f.value
      this.text(value, x + 16, this.y + 29, f.value.length > 8 ? 13 : 19, true, c)
      this.text(f.label, x + 16, this.y + 45, 8.5, false, MUTED)
    })
    this.y += h + 18
  }

  private heading(title: string, x = M, width = CONTENT_W): void {
    const c = SECTION_COLORS[this.sectionIndex++ % SECTION_COLORS.length]
    this.fill(c)
    this.doc.roundedRect(x, this.y - 9, 4, 13, 2, 2, 'F')
    this.text(title.toUpperCase(), x + 11, this.y + 1, 9.5, true, INK)
    this.stroke(RULE)
    this.doc.setLineWidth(0.6)
    this.doc.line(x, this.y + 8, x + width, this.y + 8)
    this.y += 22
  }

  private addressRows(a: { lines: string[]; phone: string; withheld: boolean }): Row[] {
    const rows: Row[] = a.lines.map((l, i) => ({ label: i === 0 ? 'Address' : '', value: l }))
    if (a.withheld) rows.push({ label: '', value: 'Street address withheld at the provider’s request' })
    if (a.phone) rows.push({ label: 'Phone', value: a.phone })
    return rows
  }

  /** Two small panels side by side, each a heading and label/value rows. */
  private twoColumn(titleA: string, a: Row[], titleB: string, b: Row[]) {
    const gap = 22
    const w = (CONTENT_W - gap) / 2
    const measure = (rows: Row[]) => rows.reduce((h, r) => h + this.rowHeight(r, w, true), 0)
    const need = 30 + Math.max(measure(a), measure(b), 18)
    this.ensure(need)
    const top = this.y
    const column = (title: string, rows: Row[], x: number) => {
      this.y = top
      this.heading(title, x, w)
      if (rows.length === 0) {
        this.text('Not on file', x, this.y + 4, 9.5, false, MUTED)
        this.y += 18
        return
      }
      rows.forEach((r) => this.drawRow(r, x, w, true))
    }
    const startIndex = this.sectionIndex
    column(titleA, a, M)
    const endA = this.y
    this.sectionIndex = startIndex + 1
    column(titleB, b, M + w + gap)
    this.y = Math.max(endA, this.y) + 8
  }

  private rowHeight(r: Row, width: number, narrow: boolean): number {
    const labelW = narrow ? 52 : 118
    const lines = this.wrap(r.value, width - labelW, 9.5, false)
    return Math.max(lines.length, 1) * 12.5 + 5
  }

  private drawRow(r: Row, x: number, width: number, narrow: boolean) {
    const labelW = narrow ? 52 : 118
    const lines = this.wrap(r.value, width - labelW, 9.5, false)
    if (r.label) this.text(r.label, x, this.y + 4, 8.5, false, MUTED)
    lines.forEach((l, i) => this.text(l, x + labelW, this.y + 4 + i * 12.5, 9.5, false, INK))
    this.y += Math.max(lines.length, 1) * 12.5 + 5
  }

  private rowsSection(title: string, rows: Row[], cols: 1 | 2) {
    if (rows.length === 0) return
    const gap = 22
    const colW = (CONTENT_W - gap * (cols - 1)) / cols
    const per = Math.ceil(rows.length / cols)
    const groups = Array.from({ length: cols }, (_, i) => rows.slice(i * per, (i + 1) * per))
    const height = Math.max(
      ...groups.map((g) => g.reduce((h, r) => h + this.rowHeight(r, colW, false), 0)),
    )
    this.ensure(height + 34)
    this.heading(title)
    const top = this.y
    let bottom = top
    groups.forEach((g, i) => {
      this.y = top
      g.forEach((r) => this.drawRow(r, M + i * (colW + gap), colW, false))
      bottom = Math.max(bottom, this.y)
    })
    this.y = bottom + 8
  }

  private taxonomies() {
    const list = this.v.taxonomies
    if (list.length === 0) return
    this.ensure(70)
    this.heading(`Specialties and licenses (${list.length})`)
    const cols = [
      { label: 'SPECIALTY', x: M + 8, w: 262 },
      { label: 'CODE', x: M + 280, w: 70 },
      { label: 'LICENSE', x: M + 360, w: CONTENT_W - 368 },
    ]
    const header = () => {
      this.fill(NAVY)
      this.doc.roundedRect(M, this.y - 8, CONTENT_W, 18, 4, 4, 'F')
      cols.forEach((c) => this.text(c.label, c.x, this.y + 4, 7.5, true, WHITE))
      this.y += 20
    }
    header()
    list.forEach((t, i) => {
      const nameLines = this.wrap(
        t.name + (t.isPrimary ? '  (Primary)' : ''),
        cols[0].w,
        9.5,
        t.isPrimary,
      )
      const path = [t.grouping, t.classification, t.specialization].filter(Boolean).join(' > ')
      const pathLines = path ? this.wrap(path, cols[0].w, 8, false) : []
      const license = t.licenseNumber
        ? `${t.licenseState ? `${t.licenseState}  ` : ''}${t.licenseNumber}`
        : 'None on file'
      const h = Math.max(nameLines.length * 12 + pathLines.length * 10 + 8, 22)
      if (this.y + h > PAGE_H - FOOTER_H - 4) {
        this.doc.addPage()
        this.y = M + 8
        header()
      }
      if (i % 2 === 0) {
        this.fill(PANEL)
        this.doc.rect(M, this.y - 8, CONTENT_W, h, 'F')
      }
      nameLines.forEach((l, k) =>
        this.text(l, cols[0].x, this.y + 4 + k * 12, 9.5, t.isPrimary, t.isPrimary ? GREEN : INK),
      )
      pathLines.forEach((l, k) =>
        this.text(l, cols[0].x, this.y + 4 + nameLines.length * 12 + k * 10, 8, false, MUTED),
      )
      this.text(t.code, cols[1].x, this.y + 4, 9, true, TEAL)
      this.text(license, cols[2].x, this.y + 4, 9.5, false, t.licenseNumber ? INK : MUTED)
      this.y += h
    })
    this.y += 16
  }

  private timeline() {
    const events = this.v.timeline
    if (events.length === 0) return
    this.ensure(30 + events.length * 17)
    this.heading('Registry history')
    const lineX = M + 6
    this.stroke(RULE)
    this.doc.setLineWidth(1.2)
    this.doc.line(lineX, this.y - 2, lineX, this.y + (events.length - 1) * 17 + 2)
    events.forEach((e, i) => {
      const c =
        e.label === 'Deactivated' ? RED : e.label === 'Reactivated' ? GREEN : SECTION_COLORS[4]
      this.fill(c)
      this.doc.circle(lineX, this.y + 2, 3.6, 'F')
      this.text(`${e.label}: ${e.date}`, M + 22, this.y + 4, 9.5, true, INK)
      this.text(e.note, M + 22 + 190, this.y + 4, 9, false, MUTED)
      this.y += i < events.length - 1 ? 17 : 12
    })
    this.y += 14
  }

  private footers() {
    const total = this.doc.getNumberOfPages()
    const asOf = this.dataAsOf
      ? `Registry data current as of ${formatDate(this.dataAsOf)}`
      : 'Source: CMS NPPES registry'
    for (let i = 1; i <= total; i++) {
      this.doc.setPage(i)
      this.stroke(RULE)
      this.doc.setLineWidth(0.6)
      this.doc.line(M, PAGE_H - FOOTER_H, PAGE_W - M, PAGE_H - FOOTER_H)
      this.text(
        `${this.v.name || this.v.npi}  |  NPI ${this.v.npi}`,
        M,
        PAGE_H - FOOTER_H + 16,
        8,
        true,
        MUTED,
      )
      this.text(
        `${asOf}  |  Generated ${this.longDate(this.now)}`,
        M,
        PAGE_H - FOOTER_H + 27,
        8,
        false,
        MUTED,
      )
      this.text(
        'Public CMS NPPES and other public data. Not a credential verification service; confirm licensure with the issuing state board.',
        M,
        PAGE_H - FOOTER_H + 38,
        7.5,
        false,
        MUTED,
      )
      this.text(`Page ${i} of ${total}`, PAGE_W - M, PAGE_H - FOOTER_H + 16, 8, true, MUTED, {
        align: 'right',
      })
      this.text('Generated by nullref.io', PAGE_W - M, PAGE_H - FOOTER_H + 27, 8, false, MUTED, {
        align: 'right',
      })
    }
  }

  private longDate(d: Date): string {
    const iso = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
    return formatDate(iso)
  }
}
