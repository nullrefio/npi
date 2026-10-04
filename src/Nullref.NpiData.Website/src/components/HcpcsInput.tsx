import { useState } from 'react'
import { CODE, parseHcpcs } from '../lib/hcpcs'

/**
 * Free text for HCPCS procedure codes. The text is kept locally so a half typed code or a trailing comma survives; only whole five
 * character codes reach the search. Cleared from outside (Clear all) it empties itself.
 */
export function HcpcsInput({
  codes,
  onChange,
}: {
  codes: string[]
  onChange: (codes: string[]) => void
}) {
  const [text, setText] = useState(codes.join(', '))
  // When the form is reset from outside, drop the text too (the parent's list is empty while ours is not).
  if (codes.length === 0 && parseHcpcs(text).length > 0) setText('')
  const ignored = text
    .split(/[\s,;]+/)
    .filter(Boolean)
    .filter((c) => !CODE.test(c))
  return (
    <div className="field">
      <label htmlFor="f-hcpcs">Procedure codes (HCPCS)</label>
      <input
        id="f-hcpcs"
        type="text"
        placeholder="e.g. 27447, 99214"
        value={text}
        onChange={(e) => {
          setText(e.target.value)
          onChange(parseHcpcs(e.target.value))
        }}
      />
      <p className="muted fine">
        Providers with one of these among their ten most frequent Medicare services.
        {ignored.length > 0 ? ` Not used yet: ${ignored.join(', ')} (codes have 5 characters).` : ''}
      </p>
    </div>
  )
}
