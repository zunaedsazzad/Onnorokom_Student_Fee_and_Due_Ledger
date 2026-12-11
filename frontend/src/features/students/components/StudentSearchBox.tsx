import { useEffect, useState } from 'react'
import { Icon } from '@/shared/ui/Icon'
import { useT } from '@/shared/i18n/lang'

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
  const t = useT()

  return (
    <div className="field f-search">
      <label className="label" htmlFor="student-search">
        {t('Search')}
      </label>
      <div className="search-wrap">
        <Icon name="search" size={20} strokeWidth={2.2} />
        <input
          id="student-search"
          className="input search-input"
          type="search"
          value={text}
          onChange={(e) => setText(e.target.value)}
          placeholder={t('Name or mobile')}
          autoComplete="off"
          // The list is where most desk work starts: put the cursor straight in the search box.
          // oxlint-disable-next-line jsx-a11y/no-autofocus
          autoFocus
        />
      </div>
    </div>
  )
}
