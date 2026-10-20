import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'
import { Alert, Button, Field } from '../components/ui/Primitives'
import { BRAND_ASSETS, BRAND_FLOWERS } from '../lib/brand'

const DEMO_EMAIL = 'demo@example.com'

export function LoginPage() {
  const { signIn, loading } = useAuth()
  const navigate = useNavigate()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState<{ email?: string; password?: string }>({})
  const [alert, setAlert] = useState<string | null>(null)

  const validate = () => {
    const next: { email?: string; password?: string } = {}
    if (!email.trim()) next.email = 'Email is required.'
    else if (!/^\S+@\S+\.\S+$/.test(email.trim())) next.email = 'Email format is invalid.'
    if (!password) next.password = 'Password is required.'
    else if (password.length < 6) next.password = 'At least 6 characters.'
    setErrors(next)
    return Object.keys(next).length === 0
  }

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setAlert(null)
    if (!validate()) return
    try {
      await signIn(email.trim().toLowerCase(), password)
      navigate('/dashboard')
    } catch (err) {
      setAlert(err instanceof Error ? err.message.replace(/^.*—\s*/, '') : 'Could not sign you in.')
    }
  }

  const signInAs = async (demoEmail: string) => {
    setAlert(null)
    try {
      await signIn(demoEmail, 'demo1234')
      navigate('/dashboard')
    } catch (err) {
      setAlert(err instanceof Error ? err.message.replace(/^.*—\s*/, '') : 'Could not sign you in.')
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
			<img src={BRAND_ASSETS.logo} alt="logo" />
		</div>
        <h1 className="auth-title">Welcome back</h1>
        <p className="auth-subtitle">The vault missed you — log in and check on your money.</p>
      </div>

      <form className="auth-card form-stack" onSubmit={submit} noValidate>
        {alert ? <Alert message={alert} /> : null}
        <Field label="Email" error={errors.email}>
          <input
            className="input-field"
            type="email"
            placeholder="you@example.com"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </Field>
        <Field label="Password" error={errors.password}>
          <input
            className="input-field"
            type="password"
            placeholder="At least 6 characters"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </Field>
        <Button type="submit" variant="primary" block disabled={loading}>
          {loading ? 'Logging in…' : 'Log in'}
        </Button>
        <Button variant="outline" block onClick={() => void signInAs(DEMO_EMAIL)} disabled={loading}>
          Use demo account
        </Button>
      </form>

      <p className="auth-switch">
        New here? <Link to="/signup">Create an account</Link>
      </p>
    </div>
  )
}

export default LoginPage
