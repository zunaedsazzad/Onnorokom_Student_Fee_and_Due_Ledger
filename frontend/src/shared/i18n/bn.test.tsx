import { act, render, screen } from '@testing-library/react'
import { Button } from '@/shared/ui/Button'
import { BN, BN_PATTERNS } from './bn'
import { setLang, translate } from './lang'

// Every source file, as text, so the test sees the strings the interface can show.
const sources = import.meta.glob(
  ['/src/**/*.{ts,tsx}', '!/src/**/*.test.{ts,tsx}', '!/src/test/**'],
  {
    query: '?raw',
    import: 'default',
    eager: true,
  },
) as Record<string, string>

const QUOTED = /'((?:[^'\\]|\\.)*)'|"((?:[^"\\]|\\.)*)"/g

/** English strings handed to t(), <T>, translate() or to props the shared components translate. */
function uiStrings(): Map<string, string> {
  const found = new Map<string, string>()
  const add = (text: string, file: string) => {
    const clean = text.replace(/\s+/g, ' ').trim()
    // Pure Bangla labels (ভর্তি, টাকা নাও) and the EN switch label need no entry.
    if (/[A-Za-z]{2,}/.test(clean) && clean !== 'EN') found.set(clean, file)
  }
  for (const [file, text] of Object.entries(sources)) {
    if (file.includes('/i18n/')) continue
    for (const call of text.matchAll(/\bt\(\s*((?:[^()'"]|'[^']*'|"[^"]*")*?)\s*(?:,\s*\{|\))/g))
      for (const q of call[1]!.matchAll(QUOTED)) add(q[1] ?? q[2]!, file)
    for (const m of text.matchAll(/<T>([^<]+)<\/T>/g)) add(m[1]!, file)
    for (const m of text.matchAll(/translate\('([^']+)'/g)) add(m[1]!, file)
    for (const m of text.matchAll(/\b(?:header|group):\s*'([^']+)'/g)) add(m[1]!, file)
    for (const m of text.matchAll(/\blabel:\s*'([^']+)',\s*icon/g)) add(m[1]!, file)
    for (const m of text.matchAll(
      /\b(?:label|hint|title|subtitle|emptyMessage|loadingLabel|pendingText|why|caption|detail)="([^"]+)"/g,
    ))
      add(m[1]!, file)
    for (const m of text.matchAll(/const DEFAULT_WHY = '([^']+)'/g)) add(m[1]!, file)
    for (const m of text.matchAll(/<(EmptyState|PanelTitle|Button)\b[^>]*>\s*([^<{}]+?)\s*<\/\1>/g))
      add(m[2]!, file)
  }
  return found
}

const placeholders = (text: string) => [...text.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort()

describe('Bangla translations', () => {
  it('cover every English string the interface shows', () => {
    const strings = uiStrings()
    // Guards the scan itself: if it stopped finding strings, "nothing missing" would mean nothing.
    expect(strings.size).toBeGreaterThan(250)
    const missing = [...strings]
      .filter(([text]) => BN[text] === undefined && !BN_PATTERNS.some(([re]) => re.test(text)))
      .map(([text, file]) => `${text}   (${file})`)
    expect(missing).toEqual([])
  })

  it('keep the same {placeholders} as the English', () => {
    const broken = Object.entries(BN).filter(
      ([en, bn]) => placeholders(en).join() !== placeholders(bn).join(),
    )
    expect(broken).toEqual([])
  })

  it('fill placeholders and fall back to English for unknown text', () => {
    expect(translate('Receipt {no} issued', 'bn', { no: '0010000042' })).toBe(
      'রসিদ 0010000042 তৈরি হয়েছে',
    )
    expect(translate('Receipt {no} issued', 'en', { no: '0010000042' })).toBe(
      'Receipt 0010000042 issued',
    )
    expect(translate('A message the server made up', 'bn')).toBe('A message the server made up')
  })

  it('translates validation messages that carry numbers', () => {
    expect(translate('Amount 8000 is more than the current due of 7300.', 'bn')).toBe(
      'পরিমাণ 8000 বর্তমান বকেয়া 7300-এর বেশি।',
    )
    expect(translate('Name can be at most 100 characters.', 'bn')).toBe(
      'নাম সর্বোচ্চ 100 অক্ষরের হতে পারে।',
    )
  })
})

describe('Switching language', () => {
  afterEach(() => act(() => setLang('en')))

  it('re-renders shared components in Bangla and back', () => {
    render(<Button>Print receipt</Button>)
    expect(screen.getByRole('button')).toHaveTextContent('Print receipt')
    act(() => setLang('bn'))
    expect(screen.getByRole('button')).toHaveTextContent('রসিদ প্রিন্ট করুন')
    expect(document.documentElement.lang).toBe('bn')
    act(() => setLang('en'))
    expect(screen.getByRole('button')).toHaveTextContent('Print receipt')
  })
})
