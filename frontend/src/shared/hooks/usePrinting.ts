import { useEffect, useState } from 'react'
import { flushSync } from 'react-dom'

/**
 * True only while the browser prints. Paper-only markup mounts then, so it never doubles the
 * on-screen text for screen readers. `flushSync` renders it before the page is captured.
 */
export function usePrinting(): { printing: boolean; printedAt: Date } {
  const [state, setState] = useState(() => ({ printing: false, printedAt: new Date() }))
  useEffect(() => {
    const before = () => flushSync(() => setState({ printing: true, printedAt: new Date() }))
    const after = () => setState((s) => ({ ...s, printing: false }))
    window.addEventListener('beforeprint', before)
    window.addEventListener('afterprint', after)
    return () => {
      window.removeEventListener('beforeprint', before)
      window.removeEventListener('afterprint', after)
    }
  }, [])
  return state
}
