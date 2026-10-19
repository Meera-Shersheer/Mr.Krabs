import type { ButtonHTMLAttributes, ReactNode } from 'react'

/* ---------------- Button ---------------- */
type Variant = 'primary' | 'outline' | 'ghost'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant
  block?: boolean
}

export function Button({ variant = 'primary', block, className = '', type = 'button', ...rest }: ButtonProps) {
  const cls = `btn btn--${variant}${block ? ' btn--block' : ''} ${className}`.trim()
  return <button type={type} className={cls} {...rest} />
}

/* ---------------- Field wrapper ---------------- */
interface FieldProps {
  label?: string
  error?: string
  children: ReactNode
}

export function Field({ label, error, children }: FieldProps) {
  return (
    <label className="field">
      {label ? <span className="field-label">{label}</span> : null}
      {children}
      {error ? <span className="field-error">{error}</span> : null}
    </label>
  )
}

/* ---------------- Page-level alert ---------------- */
export function Alert({ message }: { message: string }) {
  return (
    <div className="auth-alert" role="alert">
      {message}
    </div>
  )
}
