/**
 * Central HTTP client.
 *
 * Set `VITE_API_URL` (e.g. https://localhost:7050/api) in a `.env` file to talk
 * to a real backend. When it is missing (or a request fails) services fall back
 * to local mock data so the UI keeps working end-to-end.
 */

const BASE_URL = (import.meta.env.VITE_API_URL ?? '').replace(/\/+$/, '')

export const API_ENABLED = BASE_URL.length > 0

export const TOKEN_STORAGE_KEY = 'krabsauth.session'

export class ApiError extends Error {
  status: number
  constructor(message: string, status: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

export function getStoredToken(): string | null {
  try {
    const raw = localStorage.getItem(TOKEN_STORAGE_KEY)
    return raw ? (JSON.parse(raw).token as string) : null
  } catch {
    return null
  }
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  signal?: AbortSignal
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  if (!API_ENABLED) {
    throw new ApiError('VITE_API_URL is not configured — running in mock mode.', 0)
  }

  const token = getStoredToken()
  const res = await fetch(`${BASE_URL}${path}`, {
    method: options.method ?? 'GET',
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
    signal: options.signal,
  })

  if (!res.ok) {
    let message = `Request failed: ${res.status}`
    try {
      const problem = await res.json()
      if (typeof problem?.message === 'string') message = problem.message
    } catch {
      /* non-JSON body */
    }
    throw new ApiError(message, res.status)
  }

  if (res.status === 204) return undefined as T
  return (await res.json()) as T
}

/**
 * Wraps an API call with a mock fallback. When the backend is not configured
 * (or a call throws) the local `mock` producer is used instead, keeping the
 * prototype fully usable before real endpoints are wired up.
 */
export async function withMockFallback<T>(apiCall: () => Promise<T>, mock: () => T | Promise<T>): Promise<T> {
  if (!API_ENABLED) return mock()
  try {
    return await apiCall()
  } catch (error) {
    console.warn(`[api] falling back to mock data: ${error instanceof Error ? error.message : error}`)
    return mock()
  }
}

export const delay = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

export { request as httpClient }
