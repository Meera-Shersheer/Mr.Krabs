/**
 * Builds a query string and omits empty values so the backend only receives
 * the filters the user actually set.
 */
export function toQueryString(params: object): string {
	const search = new URLSearchParams();

	for (const [key, value] of Object.entries(params)) {
		if (value === null || value === undefined || value === "") continue;
		search.set(key, String(value));
	}

	return search.toString();
}
