import type { ButtonHTMLAttributes } from 'react'

type Variant = 'primary' | 'secondary' | 'danger' | 'link'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant
  /** While true the button is disabled and announces it is busy (FR-UI-02). */
  pending?: boolean
  pendingText?: string
}

export function Button({
  variant = 'primary',
  pending = false,
  pendingText,
  disabled,
  className,
  children,
  type = 'button',
  ...rest
}: ButtonProps) {
  return (
    <button
      {...rest}
      type={type}
      className={['btn', `btn-${variant}`, className].filter(Boolean).join(' ')}
      disabled={disabled || pending}
      aria-busy={pending || undefined}
    >
      {pending ? (pendingText ?? 'Please wait…') : children}
    </button>
  )
}
