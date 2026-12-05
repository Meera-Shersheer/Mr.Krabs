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
			// the saved token is expired or invalid
			tokenStorage.clear();
			window.dispatchEvent(new Event("auth:logout"));
		}

		const errorData = await res.json().catch(() => null);

		// // Extract standard .NET error fields, checking for both camelCase and PascalCase
		// const errorMessage = errorData?.message ?? errorData?.Message ?? res.statusText;
		// const errorDetails = errorData?.details ?? errorData?.Details ?? null;

		const errorMessage =
		  errorData?.message ??
		  errorData?.Message ??
		  errorData?.detail ??
		  errorData?.Detail ??
		  errorData?.title ??
		  errorData?.Title ??
		  res.statusText ??
		  "Something went wrong.";
			
		const fieldErrors =
		  errorData?.errors ??
		  errorData?.Errors ??
		  undefined;
			
		throw new ApiError(
		  res.status,
		  errorMessage,
		  fieldErrors
		);
	}

	// 204 No Content (typical for DELETE / PUT)
	if (res.status === 204) {
		return undefined as T;
	}

	return res.json() as Promise<T>;
}