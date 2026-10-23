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
	const res = await fetch(`${BASE_URL}${path}`, {
		...options,
		headers: {
			"Content-Type": "application/json",
			...options.headers,
		},
	});

	if (!res.ok) {
		// ASP.NET returns ProblemDetails / ValidationProblemDetails
		const problem = await res.json().catch(() => null);
		throw new ApiError(
			res.status,
			problem?.title ?? problem?.message ?? res.statusText,
			problem?.errors
		);
	}

	// 204 No Content (typical for DELETE / PUT)
	if (res.status === 204) {
		return undefined as T;
	}

	return res.json() as Promise<T>;
}