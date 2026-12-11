import { useEffect, useId, useRef, type ReactNode } from 'react'
import { Icon, type IconName } from './Icon'
import { useTNode } from '@/shared/i18n/lang'

interface DialogProps {
  open: boolean
  title: ReactNode
  onClose: () => void
  children: ReactNode
  footer?: ReactNode
  icon?: IconName
}

/**
 * In-page modal built on the native <dialog> element (focus trap, Esc, backdrop). Used for confirm
 * steps instead of browser alerts (FR-RV-05).
 */
export function Dialog({ open, title, onClose, children, footer, icon }: DialogProps) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const tn = useTNode()

  useEffect(() => {
    const dialog = ref.current
    if (!dialog) return
    if (open && !dialog.open) dialog.showModal()
    if (!open && dialog.open) dialog.close()
  }, [open])

  return (
    <dialog
      ref={ref}
      className="dlg"
      aria-labelledby={titleId}
      onCancel={(event) => {
        event.preventDefault()
        onClose()
      }}
    >
      {open && (
        <>
          <div className="dlg-head">
            {icon && (
              <span className="dlg-icon">
                <Icon name={icon} size={20} />
              </span>
            )}
            <h2 id={titleId}>{tn(title)}</h2>
          </div>
          <div className="dlg-body">{children}</div>
          {footer && <div className="dlg-foot">{footer}</div>}
        </>
      )}
    </dialog>
  )
}
