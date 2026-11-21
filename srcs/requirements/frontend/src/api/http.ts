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

		const errorData = await res.json().catch(() => null);

		let errorMessage = res.statusText;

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
			const fieldErrors = errorData.errors;
			if (fieldErrors && typeof fieldErrors === "object") {
				const messages = Object.values(fieldErrors as Record<string, string[]>)
					.flat()
					.filter((message): message is string => typeof message === "string");
				if (messages.length > 0) errorMessage = messages.join(" ");
			}
			if (errorMessage === res.statusText) {
				errorMessage =
					errorData.message ?? errorData.Message ?? errorData.title ?? res.statusText;
			}
		}

		const errorDetails = errorData?.errors ?? null;

		throw new ApiError(
			res.status,
			errorMessage,
			errorDetails
		);
	}

	// 204 No Content (typical for DELETE / PUT)
	if (res.status === 204) {
		return undefined as T;
	}

	return res.json() as Promise<T>;
}