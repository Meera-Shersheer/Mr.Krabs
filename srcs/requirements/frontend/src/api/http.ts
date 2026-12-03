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
		this.name = "ApiError";
		this.status = status;
		this.fieldErrors = fieldErrors;
	}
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

export async function http<T>(path: string, options: RequestInit = {}): Promise<T> {
	const token = tokenStorage.get();

	const res = await fetch(`${BASE_URL}${path}`, {
		...options,
		headers: {
			"Content-Type": "application/json",
			...(token ? { Authorization: `Bearer ${token}` } : {}),
			...options.headers,
		},
	});

	if (!res.ok) {
		if (res.status === 401 && token) {
			tokenStorage.clear();
			window.dispatchEvent(new Event("auth:logout"));
		}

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

		throw new ApiError(res.status, errorMessage, errorDetails);
	}

	// 204 No Content (typical for DELETE / PUT)
	if (res.status === 204) {
		return undefined as T;
	}

	return res.json() as Promise<T>;
}