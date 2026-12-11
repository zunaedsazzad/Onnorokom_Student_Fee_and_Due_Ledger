import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react'
import { Icon } from './Icon'
import { useT } from '@/shared/i18n/lang'

type ToastKind = 'success' | 'error' | 'info'

interface Toast {
  id: number
  kind: ToastKind
  message: string
}

interface ToastApi {
  show: (message: string, kind?: ToastKind) => void
}

const ToastContext = createContext<ToastApi | null>(null)
const TOAST_MS = 5000
const TOAST_ICON = { success: 'check', error: 'alertCircle', info: 'info' } as const
let nextId = 1

/** Success / error toasts, e.g. "Receipt 0010000042 issued" (FR-UI-06). */
export function ToastProvider({ children }: { children: ReactNode }) {
  // Messages are stored in English and shown in the current language, even after a switch.
  const tr = useT()
  const [toasts, setToasts] = useState<Toast[]>([])

  const dismiss = useCallback(
    (id: number) => setToasts((all) => all.filter((t) => t.id !== id)),
    [],
  )

  const show = useCallback(
    (message: string, kind: ToastKind = 'success') => {
      const id = nextId++
      setToasts((all) => [...all, { id, kind, message }])
      window.setTimeout(() => dismiss(id), TOAST_MS)
    },
    [dismiss],
  )

  const api = useMemo(() => ({ show }), [show])

  return (
    <ToastContext.Provider value={api}>
      {children}
      <div className="toasts" aria-live="polite">
        {toasts.map((t) => (
          <div key={t.id} className={`toast toast-${t.kind}`} role="status">
            <span className="toast-icon">
              <Icon name={TOAST_ICON[t.kind]} size={16} strokeWidth={2.6} />
            </span>
            <span>{tr(t.message)}</span>
            <button
              type="button"
              className="toast-close"
              aria-label={tr('Dismiss')}
              onClick={() => dismiss(t.id)}
            >
              <Icon name="close" size={18} />
            </button>
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  )
}

// Hook lives beside its provider on purpose; fast refresh falls back to a full reload here.
// oxlint-disable-next-line react/only-export-components
export function useToast(): ToastApi {
  const ctx = useContext(ToastContext)
  if (!ctx) throw new Error('useToast must be used inside <ToastProvider>')
  return ctx
}
