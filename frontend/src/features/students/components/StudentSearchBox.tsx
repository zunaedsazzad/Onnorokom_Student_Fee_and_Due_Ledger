import { useEffect, useState } from 'react'

const DEBOUNCE_MS = 300

/** Search by name or mobile; waits until typing pauses before searching (FR-SL-02). */
export function StudentSearchBox({
  value,
  onSearch,
}: {
  value: string
  onSearch: (q: string) => void
}) {
  const [text, setText] = useState(value)
  const [lastValue, setLastValue] = useState(value)

  // The URL changed from outside (back button, a link): show what it says.
  if (value !== lastValue) {
    setLastValue(value)
    setText(value)
  }

  useEffect(() => {
    if (text.trim() === value) return
    const timer = setTimeout(() => onSearch(text.trim()), DEBOUNCE_MS)
    return () => clearTimeout(timer)
  }, [text, value, onSearch])

  return (
    <div className="field search-field">
      <label htmlFor="student-search">Search</label>
      <input
        id="student-search"
        type="search"
        value={text}
        onChange={(e) => setText(e.target.value)}
        placeholder="Name or mobile"
        autoComplete="off"
      />
    </div>
  )
}
