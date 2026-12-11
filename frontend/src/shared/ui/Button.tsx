import type { ButtonHTMLAttributes } from 'react'
import { useT, useTNode } from '@/shared/i18n/lang'

type Variant = 'primary' | 'secondary' | 'danger' | 'link' | 'pay'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant
  size?: 'small' | 'normal'
  /** While true the button is disabled and announces it is busy (FR-UI-02). */
  pending?: boolean
  pendingText?: string
}

export function Button({
  variant = 'primary',
  size = 'normal',
  pending = false,
  pendingText,
  disabled,
  className,
  children,
  type = 'button',
  ...rest
}: ButtonProps) {
  const t = useT()
  const tn = useTNode()
  return (
    <button
      {...rest}
      type={type}
      className={['btn', `btn-${variant}`, size === 'small' && 'btn-small', className]
        .filter(Boolean)
        .join(' ')}
      disabled={disabled || pending}
      aria-busy={pending || undefined}
    >
      {pending ? (
        <>
          <span className="spinner" aria-hidden="true" />
          {t(pendingText ?? 'Please wait…')}
        </>
      ) : (
        tn(children)
      )}
    </button>
  )
}
