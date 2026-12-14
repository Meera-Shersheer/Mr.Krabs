export const formatMoney = (amount: number) =>
	new Intl.NumberFormat(undefined, { style: "currency", currency: "JOD" }).format(amount);

const isValidDate = (date: Date) => !Number.isNaN(date.getTime());

export function parseUtcTimestamp(value: string): Date {
	const normalized = value?.trim();
	if (!normalized) return new Date(Number.NaN);

	const hasTimezone = /(?:Z|[+-]\d{2}:\d{2})$/i.test(normalized);
	const date = new Date(hasTimezone ? normalized : `${normalized}Z`);
	return date;
}

export function formatDateTime(value: string | null | undefined): string {
	if (!value?.trim()) return "";
	const date = parseUtcTimestamp(value);
	if (!isValidDate(date)) return "";
	return new Intl.DateTimeFormat(undefined, {
		dateStyle: "medium",
		timeStyle: "short",
	}).format(date);
}

export function formatDate(value: string | null | undefined): string {
	if (!value?.trim()) return "";
	const date = parseUtcTimestamp(value);
	if (!isValidDate(date)) return "";
	return new Intl.DateTimeFormat(undefined, { dateStyle: "medium" }).format(date);
}

export function formatDateOnly(value: string | null | undefined): string {
	const normalized = value?.trim();
	if (!normalized) return "";
	const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(normalized);
	if (!match) return "";

	const [, year, month, day] = match;
	const date = new Date(Number(year), Number(month) - 1, Number(day));
	if (
		!isValidDate(date) ||
		date.getFullYear() !== Number(year) ||
		date.getMonth() !== Number(month) - 1 ||
		date.getDate() !== Number(day)
	) {
		return "";
	}

	return new Intl.DateTimeFormat(undefined, { dateStyle: "medium" }).format(date);
}

export function todayLocalISO(): string {
	const now = new Date();
	const year = now.getFullYear();
	const month = String(now.getMonth() + 1).padStart(2, "0");
	const day = String(now.getDate()).padStart(2, "0");
	return `${year}-${month}-${day}`;
}
