import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'
import { Alert, Button, Field } from '../components/ui/Primitives'
import type { SignupInput } from '../types'
import { BRAND_ASSETS, BRAND_FLOWERS } from '../lib/brand'

interface FormState {
  fullName: string
  email: string
  password: string
  confirm: string
}

const EMPTY_FORM: FormState = { fullName: '', email: '', password: '', confirm: '' }

export function SignupPage() {
  const { signUp, loading } = useAuth()
  const navigate = useNavigate()

  const [form, setForm] = useState<FormState>(EMPTY_FORM)
  const [errors, setErrors] = useState<Partial<Record<keyof FormState, string>>>({})
  const [alert, setAlert] = useState<string | null>(null)

  const set = (key: keyof FormState) => (value: string) => setForm((f) => ({ ...f, [key]: value }))

  const validate = () => {
    const next: Partial<Record<keyof FormState, string>> = {}
    if (!form.fullName.trim()) next.fullName = 'Full name is required.'
    if (!form.email.trim()) next.email = 'Email is required.'
    else if (!/^\S+@\S+\.\S+$/.test(form.email.trim())) next.email = 'Email format is invalid.'
    if (!form.password) next.password = 'Password is required.'
    else if (form.password.length < 6) next.password = 'At least 6 characters.'
    if (!form.confirm) next.confirm = 'Please confirm your password.'
    else if (form.confirm !== form.password) next.confirm = 'Passwords do not match.'
    setErrors(next)
    return Object.keys(next).length === 0
  }

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setAlert(null)
    if (!validate()) return
    try {
      const payload: SignupInput = {
        fullName: form.fullName.trim(),
        email: form.email.trim().toLowerCase(),
        password: form.password,
      }
      await signUp(payload)
      navigate('/dashboard')
    } catch (err) {
      setAlert(err instanceof Error ? err.message.replace(/^.*—\s*/, '') : 'Could not create your account.')
    }
  }

  return (
    <div className="auth-shell">
      <img className="auth-decor auth-decor--flower-tl" src={BRAND_FLOWERS.blue} alt="" aria-hidden="true" />
      <img className="auth-decor auth-decor--flower-br" src={BRAND_FLOWERS.purple} alt="" aria-hidden="true" />
      <img className="auth-decor auth-decor--flower-tr" src={BRAND_FLOWERS.orange} alt="" aria-hidden="true" />
      <img className="auth-mascot" src={BRAND_ASSETS.krabsWave} alt="" aria-hidden="true" />
      <div className="auth-hero">
        <div className="auth-hero__logo" aria-hidden="true">
			<img src={BRAND_ASSETS.logo} />
		</div>
        <h1 className="auth-title">Create your account</h1>
        <p className="auth-subtitle">Sign up and start tracking every shiny dime.</p>
      </div>

      <form className="auth-card form-stack" onSubmit={submit} noValidate>
        {alert ? <Alert message={alert} /> : null}
        <Field label="Full name" error={errors.fullName}>
          <input
            className="input-field"
            value={form.fullName}
            onChange={(e) => set('fullName')(e.target.value)}
            placeholder="Eugene Krabs"
          />
        </Field>
        <Field label="Email" error={errors.email}>
          <input
            className="input-field"
            type="email"
            value={form.email}
            onChange={(e) => set('email')(e.target.value)}
            placeholder="you@example.com"
          />
        </Field>
        <Field label="Password" error={errors.password}>
          <input
            className="input-field"
            type="password"
            value={form.password}
            onChange={(e) => set('password')(e.target.value)}
            placeholder="At least 6 characters"
          />
        </Field>
        <Field label="Confirm password" error={errors.confirm}>
          <input
            className="input-field"
            type="password"
            value={form.confirm}
            onChange={(e) => set('confirm')(e.target.value)}
            placeholder="Repeat your password"
          />
        </Field>
        <Button type="submit" variant="primary" block disabled={loading}>
          {loading ? 'Creating account…' : 'Create account'}
        </Button>
      </form>

      <p className="auth-switch">
        Already have an account? <Link to="/login">Log in</Link>
      </p>
    </div>
  )
}

export default SignupPage
