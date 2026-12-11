import { useCallback, useState } from 'react'
import { safeStorage } from '@/shared/lib/storage'

export type Theme = 'light' | 'dark'

const STORAGE_KEY = 'feeledger.theme'

/** The stored choice, else the operating system's preference. */
export function initialTheme(): Theme {
  const stored = safeStorage.get(STORAGE_KEY)
  if (stored === 'light' || stored === 'dark') return stored
  return typeof window !== 'undefined' &&
    window.matchMedia?.('(prefers-color-scheme: dark)').matches
    ? 'dark'
    : 'light'
}

/**
 * The design's tokens hang off `.ledger.theme-*` on the root element, so toasts and the modal
 * dialog (which leave the app's own tree) get them too.
 */
export function applyTheme(theme: Theme): void {
  const root = document.documentElement
  root.classList.add('ledger')
  root.classList.toggle('theme-dark', theme === 'dark')
  root.classList.toggle('theme-light', theme === 'light')
}

export function useTheme() {
  const [theme, setTheme] = useState<Theme>(initialTheme)
  const toggle = useCallback(() => {
    setTheme((current) => {
      const next: Theme = current === 'dark' ? 'light' : 'dark'
      safeStorage.set(STORAGE_KEY, next)
      applyTheme(next)
      return next
    })
  }, [])
  return { theme, toggle }
}
