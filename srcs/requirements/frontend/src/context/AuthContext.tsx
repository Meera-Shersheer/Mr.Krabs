import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import type { AuthSession, SignupInput } from '../types';
import { clearSession, loadStoredSession, login as apiLogin, signup as apiSignup, storeSession } from '../services/authService';

interface AuthContextValue {
  session: AuthSession | null
  loading: boolean
  error: string | null
  signIn: (email: string, password: string) => Promise<AuthSession>
  signUp: (input: SignupInput) => Promise<AuthSession>
  signOut: () => void
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthSession | null>(() => loadStoredSession())
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const persist = useCallback((next: AuthSession) => {
    storeSession(next)
    setSession(next)
  }, [])

  const signIn = useCallback(
    async (email: string, password: string) => {
      setLoading(true)
      setError(null)
      try {
        const next = await apiLogin(email, password)
        persist(next)
        return next
      } catch (err) {
        const message = err instanceof Error ? err.message : 'Sign in failed. Please try again.'
        setError(message)
        throw err
      } finally {
        setLoading(false)
      }
    },
    [persist],
  )

  const signUp = useCallback(
    async (input: SignupInput) => {
      setLoading(true)
      setError(null)
      try {
        const next = await apiSignup(input)
        persist(next)
        return next
      } catch (err) {
        const message = err instanceof Error ? err.message : 'Sign up failed. Please try again.'
        setError(message)
        throw err
      } finally {
        setLoading(false)
      }
    },
    [persist],
  )

  const signOut = useCallback(() => {
    clearSession()
    setSession(null)
  }, [])

  const value = useMemo<AuthContextValue>(
    () => ({ session, loading, error, signIn, signUp, signOut }),
    [session, loading, error, signIn, signUp, signOut],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be used inside <AuthProvider>')
  return ctx
}
