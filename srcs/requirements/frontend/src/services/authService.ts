import type { AuthSession, SignupInput, User } from '../types'
import { httpClient, withMockFallback, delay, TOKEN_STORAGE_KEY } from './apiClient'

/** Future endpoints: POST /auth/login, POST /auth/register, GET /auth/me */

export function loadStoredSession(): AuthSession | null {
  try {
    const raw = localStorage.getItem(TOKEN_STORAGE_KEY)
    return raw ? (JSON.parse(raw) as AuthSession) : null
  } catch {
    return null
  }
}

export function storeSession(session: AuthSession): void {
  localStorage.setItem(TOKEN_STORAGE_KEY, JSON.stringify(session))
}

export function clearSession(): void {
  localStorage.removeItem(TOKEN_STORAGE_KEY)
}

/** Fake session for mock mode — the delay simulates a network round-trip. */
async function demoSession(email: string, role: 'user' | 'admin' = 'user'): Promise<AuthSession> {
  await delay(450)
  const name = email.split('@')[0]?.replace(/[._-]/g, ' ') || 'Eugene'
  return {
    token: `demo-token-${role}-${Date.now()}`,
    user: {
      id: role === 'admin' ? 'admin-1' : 'demo-1',
      name: role === 'admin' ? 'Admin' : name,
      email,
      role,
    },
  }
}

export async function login(email: string, password: string): Promise<AuthSession> {
  if (!email || !password) throw new Error('Enter your email and password.')
  return withMockFallback(
    () => httpClient<AuthSession>('/auth/login', { method: 'POST', body: { email, password } }),
    () => demoSession(email.toLowerCase(), email.toLowerCase() === 'admin@example.com' ? 'admin' : 'user'),
  )
}

export async function signup(payload: SignupInput): Promise<AuthSession> {
  return withMockFallback(
    () => httpClient<AuthSession>('/auth/register', { method: 'POST', body: payload }),
    () => demoSession(payload.email.toLowerCase(), 'user'),
  )
}

export async function fetchProfile(): Promise<User> {
  if (!import.meta.env.VITE_API_URL) return demoSession('demo@example.com', 'user').then((s) => s.user)
  return httpClient<User>('/auth/me')
}
