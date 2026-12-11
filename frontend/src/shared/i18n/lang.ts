import { useCallback, useSyncExternalStore, type ReactNode } from 'react'
import { safeStorage } from '@/shared/lib/storage'
import { BN, BN_PATTERNS } from './bn'

export type Lang = 'en' | 'bn'
export type Vars = Record<string, string | number>

const STORAGE_KEY = 'feeledger.lang'
const listeners = new Set<() => void>()

let current: Lang = safeStorage.get(STORAGE_KEY) === 'bn' ? 'bn' : 'en'

/** The interface language. English unless the desk picked বাংলা (stored per browser). */
export function getLang(): Lang {
  return current
}

export function setLang(lang: Lang): void {
  if (lang === current) return
  current = lang
  safeStorage.set(STORAGE_KEY, lang)
  applyLang(lang)
  listeners.forEach((notify) => notify())
}

/** `<html lang>` drives screen-reader pronunciation and the Bangla font tweaks in CSS. */
export function applyLang(lang: Lang = current): void {
  document.documentElement.lang = lang === 'bn' ? 'bn' : 'en'
}

const subscribe = (notify: () => void) => {
  listeners.add(notify)
  return () => listeners.delete(notify)
}

const fill = (text: string, vars?: Vars) =>
  vars ? text.replace(/\{(\w+)\}/g, (all, key: string) => String(vars[key] ?? all)) : text

/**
 * English text → the current language. The English text is the key, so a missing translation
 * shows English rather than a broken key. `{name}` placeholders take `vars`. Messages built at
 * run time (server messages, "Receipt X issued") go through BN_PATTERNS; anything unknown is
 * shown as it is.
 */
export function translate(text: string, lang: Lang, vars?: Vars): string {
  if (lang === 'en') return fill(text, vars)
  const known = BN[text]
  if (known !== undefined) return fill(known, vars)
  for (const [pattern, render] of BN_PATTERNS) {
    const match = pattern.exec(text)
    if (match) return render(match)
  }
  return fill(text, vars)
}

export function useLang(): { lang: Lang; setLang: (lang: Lang) => void } {
  const lang = useSyncExternalStore(subscribe, getLang, getLang)
  return { lang, setLang }
}

export type TFunction = (text: string, vars?: Vars) => string

/** `t('Due')` → "Due" or "বকেয়া"; re-renders when the language changes. */
export function useT(): TFunction {
  const lang = useSyncExternalStore(subscribe, getLang, getLang)
  return useCallback((text: string, vars?: Vars) => translate(text, lang, vars), [lang])
}

/** Translates a node only when it is a plain string; elements pass through untouched. */
export function useTNode(): (node: ReactNode) => ReactNode {
  const t = useT()
  return useCallback((node: ReactNode) => (typeof node === 'string' ? t(node) : node), [t])
}
