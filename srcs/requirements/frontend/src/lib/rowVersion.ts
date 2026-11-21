/**
 * The backend stores `RowVersion` as SQL Server `rowversion` (a byte array).
 * System.Text.Json sends it to us as a base64 string.
 *
 * The workspace DELETE endpoint binds `[FromQuery] byte[] rowVersion`, so the
 * bytes are sent as repeated query keys (`?rowVersion=0&rowVersion=1&...`),
 * which ASP.NET Core's collection binder handles reliably.
 */
export function rowVersionToBytes(rowVersion: string): number[] {
	if (!rowVersion) return [];

	const binary = atob(rowVersion);
	return Array.from(binary, (char) => char.charCodeAt(0));
}
