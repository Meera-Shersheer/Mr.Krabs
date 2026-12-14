
import { tokenStorage } from "../features/auth/tokenStorage";

export const API_BASE_URL = import.meta.env.VITE_API_URL ?? "/api";

const BASE_URL = API_BASE_URL;

export class ApiError extends Error {
  public status: number;
  public fieldErrors?: Record<string, string[]>;

	constructor(
		status: number,
		message: string,
		fieldErrors?: Record<string, string[]>
	) {
		super(message);
		this.name = "ApiError";
		this.status = status;
		this.fieldErrors = fieldErrors;
	}

}

type RefreshResult = "refreshed" | "invalid" | "unavailable";

interface RefreshResponse {
  token: string;
}

export function getFriendlyErrorMessage(error: unknown): string {
	if (!(error instanceof ApiError)) {
		return "Something went wrong. Please try again.";
	}

	if (error.message) return error.message;

	switch (error.status) {
		case 400:
			return "The data you entered isn't valid.";
		case 401:
			return "Your session has expired. Please sign in again.";
		case 403:
			return "You don't have permission to do this.";
		case 404:
			return "This item no longer exists. It may have been deleted.";
		case 409:
			return "This item was changed by someone else. Please reload and try again.";
		default:
			return "Something went wrong. Please try again.";
	}
}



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
  try {
    const response = await fetch(`${BASE_URL}/auth/refresh`, {
      method: "POST",
      credentials: "include",
      headers: {
        "Content-Type": "application/json",
        "X-CSRF-Protection": "1",
      },
    });

    if (!response.ok) {
      if (response.status === 400 || response.status === 401) {
        return "invalid";
      }
      return "unavailable";
    }

const data = (await response.json()) as RefreshResponse;

    if (!data.token) {
      return "unavailable";
    }

    // The refresh token remains in the HttpOnly cookie.
    tokenStorage.set(data.token);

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

  if (options.body != null && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }

  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  } else {
    headers.delete("Authorization");
  }

  return fetch(`${BASE_URL}${path}`, {
    ...options,
    credentials: "include",
    headers,
  });
}

async function readApiError(response: Response): Promise<ApiError> {
  const responseBody = await response.text();
  let errorData: unknown = null;

  if (responseBody) {
    try {
      errorData = JSON.parse(responseBody);
    } catch {
      errorData = responseBody;
    }
  }

  let errorMessage = "";

  if (typeof errorData === "string") {
    errorMessage = errorData;
  } else if (Array.isArray(errorData)) {
    errorMessage = errorData
      .map((e) => e?.description ?? e?.message ?? String(e))
      .join(" ");
  } else if (errorData && typeof errorData === "object") {
    const data = errorData as Record<string, unknown>;
    const errors = data.errors ?? data.Errors;

    if (errors && typeof errors === "object") {
      const messages = Object.values(errors as Record<string, unknown>)
        .flatMap((value) => Array.isArray(value) ? value : [value])
        .filter((value): value is string => typeof value === "string");

      errorMessage = messages.join(" ");
    }

    if (!errorMessage) {
      errorMessage = [
        data.detail,
        data.Detail,
        data.message,
        data.Message,
        data.title,
        data.Title,
      ].find(
        (value): value is string =>
          typeof value === "string" && value.trim().length > 0
      ) ?? "";
    }
  }

  const fieldErrors =
    errorData && typeof errorData === "object" && !Array.isArray(errorData)
      ? ((errorData as Record<string, unknown>).errors ??
          (errorData as Record<string, unknown>).Errors) as
          | Record<string, string[]>
          | undefined
      : undefined;

  return new ApiError(
    response.status,
    errorMessage || response.statusText || "Something went wrong.",
    fieldErrors
  );
}

export async function http<T>(path: string, options: RequestInit = {},
  authorizationToken?: string | null
): Promise<T> {
	const originalToken =
    authorizationToken === undefined
      ? tokenStorage.get()
      : authorizationToken;

  let response = await sendRequest(path, options, originalToken);

  const canRefresh =
    response.status === 401 &&
    originalToken !== null &&
    authorizationToken === undefined &&
    !shouldSkipRefresh(path);

  if (canRefresh) {
    const currentToken = tokenStorage.get();

    if (currentToken && currentToken !== originalToken) {
      response = await sendRequest(path, options, currentToken);
    } else {
      const refreshResult = await getRefreshResult();

      if (refreshResult === "refreshed") {
        response = await sendRequest(path, options, tokenStorage.get());
      } else if (refreshResult === "invalid") {
        tokenStorage.clear();
        window.dispatchEvent(new Event("auth:logout"));
      }
    }
  }

  if (!response.ok) {
    throw await readApiError(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}



export interface DownloadResult {
	blob: Blob;
	filename: string | null;
}

/** Fetches a binary response (for example a CSV or PDF export). */
export async function httpDownload(
    path: string,
    options: RequestInit = {}
): Promise<DownloadResult> {
    const originalToken = tokenStorage.get();

    const sendDownloadRequest = (token: string | null) => {
        const headers = new Headers(options.headers);

        if (token) {
            headers.set("Authorization", `Bearer ${token}`);
        } else {
            headers.delete("Authorization");
        }

        return fetch(`${BASE_URL}${path}`, {
            ...options,
            credentials: "include",
            headers,
        });
    };

    let response = await sendDownloadRequest(originalToken);

    const canRefresh =
        response.status === 401 && originalToken !== null;

    if (canRefresh) {
        const currentToken = tokenStorage.get();

        if (currentToken && currentToken !== originalToken) {
            response = await sendDownloadRequest(currentToken);
        } else {
            const refreshResult = await getRefreshResult();

            if (refreshResult === "refreshed") {
                response = await sendDownloadRequest(tokenStorage.get());
            } else if (refreshResult === "invalid") {
                tokenStorage.clear();
                window.dispatchEvent(new Event("auth:logout"));
            }
        }
    }

    if (!response.ok) {
        throw await readApiError(response);
    }

    return {
        blob: await response.blob(),
        filename: getFilename(response.headers.get("Content-Disposition")),
    };
}


function getFilename(disposition: string | null): string | null {
  if (!disposition) return null;

  const match = /filename\*?=(?:UTF-8''|")?([^";]+)"?/i.exec(disposition);
  if (!match) return null;

  try {
    return decodeURIComponent(match[1].trim());
  } catch {
    return match[1].trim();
  }
}