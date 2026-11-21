export const formatMoney = (amount: number) =>
	new Intl.NumberFormat("en-US", { style: "currency", currency: "JOD" }).format(amount);

// "2026-10-23" -> local date without timezone shifting
export const formatDate = (iso: string) => {
	const [y, m, d] = iso.split("-").map(Number);
	return new Date(y, m - 1, d).toLocaleDateString();
};

// Full ISO timestamp from the backend (e.g. joinedAt, createdAt)
export const formatDateTime = (iso: string) => new Date(iso).toLocaleString();

// Today as "YYYY-MM-DD" in the user's local timezone
export const todayIso = () => {
	const now = new Date();
	const offset = now.getTimezoneOffset();
	return new Date(now.getTime() - offset * 60_000).toISOString().slice(0, 10);
};
