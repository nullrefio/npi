import { useState } from 'react'
import { ignoredMedicareSpecialties, parseMedicareSpecialties } from '../lib/medicareSpecialty'
import { MAX_MEDICARE_SPECIALTIES } from '../lib/searchParams'

/**
 * Free text for CMS Medicare provider type codes (for example 14-08). The text is kept locally so a half typed code or a trailing comma
 * survives; only whole codes, at most the limit, reach the search. Cleared from outside (Clear all) it empties itself.
 */
export function MedicareSpecialtyInput({
  codes,
  onChange,
}: {
  codes: string[]
  onChange: (codes: string[]) => void
}) {
  const [text, setText] = useState(codes.join(', '))
  // When the form is reset from outside, drop the text too (the parent's list is empty while ours is not).
  if (codes.length === 0 && parseMedicareSpecialties(text).length > 0) setText('')
  const ignored = ignoredMedicareSpecialties(text)
  return (
    <div className="field">
      <label htmlFor="f-medicareSpecialtyFilter">Medicare specialty codes</label>
      <input
        id="f-medicareSpecialtyFilter"
        type="text"
        placeholder="e.g. 08, 14-08"
        value={text}
        onChange={(e) => {
          setText(e.target.value)
          onChange(parseMedicareSpecialties(e.target.value))
        }}
        aria-invalid={ignored.length > 0 ? true : undefined}
      />
      <p className="muted fine">
        CMS provider type codes of the Medicare enrollment, primary or secondary (up to {MAX_MEDICARE_SPECIALTIES}).
        {ignored.length > 0 ? ` Not used: ${ignored.join(', ')}.` : ''}
      </p>
    </div>
  )
}
