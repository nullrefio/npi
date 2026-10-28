import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { BarList } from './BarList'
import { ChartFrame } from './ChartFrame'
import { ColumnChart } from './ColumnChart'
import { LineChart } from './LineChart'
import { StackedBar100 } from './StackedBar100'
import { StackedColumns } from './StackedColumns'
import { StatTile } from './StatTile'
import { zipPointBounds, zipPointFeatures } from '../../lib/zipPoints'

vi.mock('../SourceNote', () => ({ SourceNote: ({ label }: { label: string }) => <p>Source: {label}.</p> }))

const wrap = (ui: React.ReactElement) => render(<MemoryRouter>{ui}</MemoryRouter>)

describe('BarList', () => {
  const items = [
    { label: 'Family medicine', value: 1200, href: '/specialty/family-medicine' },
    { label: 'Cardiology', value: 300 },
    { label: 'Dermatology', value: 100 },
  ]
  it('renders every row with value labels, links and an accessible name per bar', () => {
    wrap(<BarList items={items} unit="clinicians" />)
    expect(screen.getByRole('link', { name: 'Family medicine' })).toHaveAttribute('href', '/specialty/family-medicine')
    expect(screen.getByText('1,200')).toBeInTheDocument()
    expect(screen.getByRole('img', { name: 'Cardiology: 300 clinicians' })).toBeInTheDocument()
  })
  it('folds the tail into an Other row', () => {
    wrap(<BarList items={items} maxItems={2} />)
    expect(screen.getByText('Other')).toBeInTheDocument()
    expect(screen.queryByText('Dermatology')).toBeNull()
  })
  it('shows the tooltip on focus and hides it on blur', () => {
    wrap(<BarList items={items} unit="clinicians" />)
    const bar = screen.getByRole('img', { name: 'Cardiology: 300 clinicians' })
    fireEvent.focus(bar)
    expect(screen.getByRole('status')).toHaveTextContent('Cardiology: 300 clinicians')
    fireEvent.blur(bar)
    expect(screen.queryByRole('status')).toBeNull()
  })
  it('renders no rows for an empty list', () => {
    wrap(<BarList items={[]} />)
    expect(screen.queryAllByRole('listitem')).toHaveLength(0)
  })
})

describe('ColumnChart', () => {
  const items = [{ label: '0–9', value: 10 }, { label: '10–19', value: 30 }, { label: 'Unknown', value: 5 }]
  it('draws one hit target per column with its value, and labels the peak', () => {
    render(<ColumnChart items={items} unit="clinicians" />)
    expect(screen.getAllByRole('img', { name: /clinicians$/ })).toHaveLength(3)
    expect(screen.getByRole('img', { name: '10–19: 30 clinicians' })).toBeInTheDocument()
    const peak = document.querySelector('text.chart-value')
    expect(peak?.textContent).toBe('30')
  })
  it('handles all zeros and no items', () => {
    const { container } = render(<ColumnChart items={[{ label: 'a', value: 0 }]} />)
    expect(container.querySelector('text.chart-value')).toBeNull()
    render(<ColumnChart items={[]} />)
  })
})

describe('StackedColumns', () => {
  it('uses the first three series, a legend and a tooltip naming every segment', () => {
    render(<StackedColumns series={['RN', 'LPN', 'Aides', 'Extra']} columns={[{ label: '2026Q1', values: [10, 20, 30, 40] }]} unit="hours" />)
    expect(screen.getByRole('list', { name: 'Legend' }).querySelectorAll('li')).toHaveLength(3)
    expect(screen.getByRole('img', { name: '2026Q1: RN 10, LPN 20, Aides 30 hours' })).toBeInTheDocument()
    expect(document.querySelectorAll('rect.chart-mark')).toHaveLength(3)
  })
})

describe('LineChart', () => {
  const labels = ['Jan', 'Feb', 'Mar']
  it('draws one primary line and labels the end value', () => {
    render(<LineChart labels={labels} series={[{ name: 'Registrations', values: [1, 2, 3] }]} />)
    expect(document.querySelector('path.chart-stroke-primary')).not.toBeNull()
    expect(document.querySelector('text.chart-value')?.textContent).toBe('3')
    expect(screen.queryByRole('list', { name: 'Legend' })).toBeNull()
  })
  it('draws two series in slots 1 and 2 with a legend, and reads values with the arrow keys', () => {
    render(<LineChart labels={labels} series={[{ name: 'Individuals', values: [1, 2, 3] }, { name: 'Organizations', values: [3, null, 1] }]} />)
    expect(document.querySelector('path.chart-stroke-1')).not.toBeNull()
    expect(document.querySelector('path.chart-stroke-2')).not.toBeNull()
    expect(screen.getByRole('list', { name: 'Legend' })).toBeInTheDocument()
    const chart = screen.getByRole('img', { name: /Line chart/ })
    fireEvent.keyDown(chart, { key: 'ArrowRight' })
    fireEvent.keyDown(chart, { key: 'ArrowRight' })
    expect(screen.getByRole('status')).toHaveTextContent('Feb: Individuals 2, Organizations no data')
    fireEvent.keyDown(chart, { key: 'Escape' })
    expect(screen.queryByRole('status')).toBeNull()
  })
})

describe('StackedBar100', () => {
  it('shows each segment share, a legend with counts, and none for a zero part', () => {
    render(<StackedBar100 segments={[{ label: 'Yes', value: 25 }, { label: 'No', value: 75 }, { label: 'Not published', value: 0 }]} />)
    expect(screen.getByRole('img', { name: '100% bar: Yes 25%, No 75%, Not published 0%' })).toBeInTheDocument()
    expect(document.querySelectorAll('rect.chart-mark')).toHaveLength(2)
    expect(screen.getByText('No: 75 (75%)')).toBeInTheDocument()
  })
})

describe('StatTile', () => {
  it('renders value, label and optional lines', () => {
    render(<StatTile value="12,400" label="Clinicians" source="CMS PPEF, Oct 2026" delta="up 3%" />)
    expect(screen.getByText('12,400')).toBeInTheDocument()
    expect(screen.getByText('Clinicians')).toBeInTheDocument()
    expect(screen.getByText('CMS PPEF, Oct 2026')).toBeInTheDocument()
    expect(screen.getByText('up 3%')).toBeInTheDocument()
  })
})

describe('ChartFrame', () => {
  const props = {
    title: 'Clinicians by specialty',
    subtitle: 'Clinicians who bill Medicare.',
    sourceKind: 'CmsPpefReassignment',
    sourceLabel: 'CMS PPEF',
    table: { columns: ['Specialty', 'Clinicians'], rows: [['Family medicine', 1200], ['Cardiology', 300]] as (string | number)[][] },
    summary: 'Family medicine is largest with 1,200 clinicians.',
  }
  it('shows the title, subtitle, hidden summary and source line', () => {
    render(<ChartFrame {...props}><p>drawing</p></ChartFrame>)
    expect(screen.getByRole('heading', { name: 'Clinicians by specialty' })).toBeInTheDocument()
    expect(screen.getByText('Clinicians who bill Medicare.')).toBeInTheDocument()
    expect(screen.getByText(props.summary)).toHaveClass('sr-only')
    expect(screen.getByText('Source: CMS PPEF.')).toBeInTheDocument()
    expect(screen.getByText('drawing')).toBeInTheDocument()
  })
  it('the Table toggle shows the same numbers and toggles back', async () => {
    render(<ChartFrame {...props}><p>drawing</p></ChartFrame>)
    await userEvent.click(screen.getByRole('button', { name: 'Table' }))
    expect(screen.getByRole('table')).toBeInTheDocument()
    expect(screen.getByRole('rowheader', { name: 'Family medicine' })).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: '1,200' })).toBeInTheDocument()
    expect(screen.queryByText('drawing')).toBeNull()
    await userEvent.click(screen.getByRole('button', { name: 'Chart' }))
    expect(screen.getByText('drawing')).toBeInTheDocument()
  })
  it('shows an empty state without a toggle or fabricated data', () => {
    render(<ChartFrame {...props} empty emptyText="Nothing yet."><p>drawing</p></ChartFrame>)
    expect(screen.getByText('Nothing yet.')).toBeInTheDocument()
    expect(screen.queryByRole('button')).toBeNull()
    expect(screen.queryByText('drawing')).toBeNull()
  })
})

describe('ZipPointLayer helpers', () => {
  const pts = [
    { id: '75201', latitude: 32.8, longitude: -96.8, count: 40, label: '75201 Dallas, TX' },
    { id: '99999', latitude: 33, longitude: -97, count: 0, label: 'none' },
    { id: '73301', latitude: NaN, longitude: -97, count: 5, label: 'bad' },
  ]
  it('keeps only points with a count and a position', () => {
    const f = zipPointFeatures(pts)
    expect(f.features).toHaveLength(1)
    expect(f.features[0].properties.count).toBe(40)
    expect(f.features[0].geometry.coordinates).toEqual([-96.8, 32.8])
  })
  it('bounds the points, falling back to the lower 48', () => {
    expect(zipPointBounds(pts)).toEqual([[-96.8, 32.8], [-96.8, 32.8]])
    expect(zipPointBounds([])[0][0]).toBeLessThan(-100)
  })
})
