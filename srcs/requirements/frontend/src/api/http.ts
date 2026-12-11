
import { tokenStorage } from "../features/auth/tokenStorage";

const BASE_URL = import.meta.env.VITE_API_URL ?? "/api";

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

export async function http<T>(path: string, options: RequestInit = {}): Promise<T> {
	const token = tokenStorage.get();

interface RefreshResponse {
  token: string;
}

await ensureOk(res, token);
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

	return res.json() as Promise<T>;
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
	const token = tokenStorage.get();

	const res = await fetch(`${BASE_URL}${path}`, {
		...options,
		headers: {
			...(token ? { Authorization: `Bearer ${token}` } : {}),
			...options.headers,
		},
	});

	await ensureOk(res, token);

	return {
		blob: await res.blob(),
		filename: getFilename(res.headers.get("Content-Disposition")),
	};
}

async function ensureOk(res: Response, token: string | null): Promise<void> {
	if (res.ok) return;

	if (res.status === 401 && token) {
		tokenStorage.clear();
		window.dispatchEvent(new Event("auth:logout"));
	}

	throw await readApiError(res);
}

async function readApiError(res: Response): Promise<ApiError> {
	const responseBody = await res.text();
	let errorData: unknown = null;
	if (responseBody) {
		try {
			errorData = JSON.parse(responseBody);
		} catch {
			errorData = responseBody;
		}
	}

	let errorMessage = "";

	// ASP.NET can return several error shapes:
	// 1. a plain string from Conflict("...") / BadRequest("...")
	// 2. an array of Identity errors: [{ code, description }]
	// 3. a validation ProblemDetails object: { title, errors: { Field: [msg] } }
	// 4. a custom object: { message: "..." }
	if (typeof errorData === "string") {
		errorMessage = errorData;
	} else if (Array.isArray(errorData)) {
		errorMessage = errorData
			.map((e) => e?.description ?? e?.message ?? String(e))
			.join(" ");
	} else if (errorData && typeof errorData === "object") {
		const responseError = errorData as Record<string, unknown>;
		const fieldErrors = responseError.errors;
		if (fieldErrors && typeof fieldErrors === "object") {
			const messages = Object.values(fieldErrors as Record<string, unknown>)
				.flatMap((value) => Array.isArray(value) ? value : [value])
				.flat()
				.filter((message): message is string => typeof message === "string");
			if (messages.length > 0) errorMessage = messages.join(" ");
		}
		if (!errorMessage) {
			errorMessage = [
				responseError.detail as string | undefined,
				responseError.Detail as string | undefined,
				responseError.message as string | undefined,
				responseError.Message as string | undefined,
				responseError.title as string | undefined,
			].find((message) => typeof message === "string" && message.trim()) ?? "";
		}
	}

	errorMessage = errorMessage.trim();
	const errorDetails =
		errorData && typeof errorData === "object" && "errors" in errorData
			? errorData.errors as Record<string, string[]>
			: undefined;

	return new ApiError(res.status, errorMessage, errorDetails);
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

export async function http<T>(
  path: string,
  options: RequestInit = {},
  authorizationToken?: string | null
): Promise<T> {
  const originalToken =
    authorizationToken === undefined
      ? tokenStorage.get()
      : authorizationToken;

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
