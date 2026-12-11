import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { App } from '@/app/App'
import { applyTheme, initialTheme } from '@/app/theme'
import { applyLang } from '@/shared/i18n/lang'
import './index.css'

const root = document.getElementById('root')
if (!root) throw new Error('Root element #root not found')

// Before the first paint, so the page never flashes the wrong theme.
applyTheme(initialTheme())
applyLang()

createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
