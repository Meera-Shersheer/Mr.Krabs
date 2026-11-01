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

		// const errorData = await res.json().catch(() => null);

		// // 1. If ASP.NET returned an array of identity errors (e.g. [{code: '...', description: '...'}])
		// let errorMessage = res.statusText;
		// if (Array.isArray(errorData)) {
		// 	errorMessage = errorData.map((e: any) => e.description).join(" ");
		// } else {
		// 	// 2. Otherwise look for standard message properties
		// 	errorMessage = errorData?.message ?? errorData?.Message ?? res.statusText;
		// }

		// const errorDetails = errorData?.errors ?? null;

		// throw new ApiError(
		// 	res.status,
		// 	errorMessage,
		// 	errorDetails
		// );

		const text = await res.text();
		let message = `Request failed with status ${res.status}`;

		if (text && text.length < 200) {
			try {
				const problem = JSON.parse(text);
				message =
					typeof problem === "string"
						? problem
						: problem?.message ?? problem?.title ?? message;
			} catch {
				message = text; // plain text, like "User is already a member."
			}
		}

		throw new Error(message);
	}

	// 204 No Content (typical for DELETE / PUT)
	if (res.status === 204) {
		return undefined as T;
	}

	return res.json() as Promise<T>;
}