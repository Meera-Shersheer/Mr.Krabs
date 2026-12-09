import { tokenStorage } from "../features/auth/tokenStorage";

const BASE_URL = import.meta.env.VITE_API_URL;

export class ApiError extends Error {
  public status: number;
  public fieldErrors?: Record<string, string[]>;

  constructor(
    status: number,
    message: string,
    fieldErrors?: Record<string, string[]>
  ) {
    super(message);
    this.status = status;
    this.fieldErrors = fieldErrors;
  }
}

type RefreshResult = "refreshed" | "invalid" | "unavailable";

interface RefreshResponse {
  token: string;
  refreshToken: string;
}

// Public authentication endpoints should not trigger a refresh attempt.
const NO_REFRESH_PATHS = [
  "/auth/register",
  "/auth/login",
  "/auth/refresh",
  "/auth/logout",
  "/auth/confirm-email",
  "/auth/resend-confirmation",
  "/auth/forgot-password",
  "/auth/reset-password",
  "/auth/google/complete",
  "/auth/2fa/setup",
  "/auth/2fa/enable",
];

let refreshPromise: Promise<RefreshResult> | null = null;

function shouldSkipRefresh(path: string): boolean {
  return NO_REFRESH_PATHS.includes(path);
}

async function refreshSession(): Promise<RefreshResult> {
  const session = tokenStorage.getSession();

  if (!session) {
    return "invalid";
  }

  try {
    const response = await fetch(`${BASE_URL}/auth/refresh`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify({
        accessToken: session.accessToken,
        refreshToken: session.refreshToken,
      }),
    });

    if (!response.ok) {
      // These responses indicate that the saved session is no longer valid.
      if (response.status === 400 || response.status === 401) {
        return "invalid";
      }

      // A server/network problem should not automatically destroy the session.
      return "unavailable";
    }

    const data = (await response.json()) as RefreshResponse;

    if (!data.token || !data.refreshToken) {
      return "unavailable";
    }

    // The backend rotates both credentials.
    tokenStorage.set(data.token, data.refreshToken);

    return "refreshed";
  } catch {
    return "unavailable";
  }
}

function getRefreshResult(): Promise<RefreshResult> {
  if (!refreshPromise) {
    refreshPromise = refreshSession().finally(() => {
      refreshPromise = null;
    });
  }

  return refreshPromise;
}

async function sendRequest(
  path: string,
  options: RequestInit,
  token: string | null
): Promise<Response> {
  const headers = new Headers(options.headers);

  headers.set("Content-Type", "application/json");

  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  } else {
    headers.delete("Authorization");
  }

  return fetch(`${BASE_URL}${path}`, {
    ...options,
    headers,
  });
}

async function parseError(response: Response): Promise<ApiError> {
  const errorData = await response.json().catch(() => null);

  const errorMessage =
    errorData?.message ??
    errorData?.Message ??
    errorData?.detail ??
    errorData?.Detail ??
    errorData?.title ??
    errorData?.Title ??
    response.statusText ??
    "Something went wrong.";

  const fieldErrors =
    errorData?.errors ??
    errorData?.Errors ??
    undefined;

  return new ApiError(response.status, errorMessage, fieldErrors);
}

export async function http<T>( path: string, options: RequestInit = {},
  authorizationToken?: string | null): Promise<T> {
  const originalToken = authorizationToken === undefined
      ? tokenStorage.get() : authorizationToken;

  let response = await sendRequest(path, options, originalToken);

  if (
    response.status === 401 &&
    originalToken &&
    !shouldSkipRefresh(path)
  ) {
    const currentToken = tokenStorage.get();

    // Another request may already have refreshed the session.
    if (currentToken && currentToken !== originalToken) {
      response = await sendRequest(path, options, currentToken);
    } else {
      const refreshResult = await getRefreshResult();

      if (refreshResult === "refreshed") {
        response = await sendRequest(
          path,
          options,
          tokenStorage.get()
        );
      } else if (refreshResult === "invalid") {
        tokenStorage.clear();
        window.dispatchEvent(new Event("auth:logout"));
      }
    }
  }

  if (!response.ok) {
    throw await parseError(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}