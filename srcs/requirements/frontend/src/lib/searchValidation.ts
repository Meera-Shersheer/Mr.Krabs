interface AmountRangeOptions {
	/** Allow negative values, for example a budget remaining amount. */
	allowNegative?: boolean;
	min?: number;
	max?: number;
}

const NON_NEGATIVE_AMOUNT = /^(\d+(\.\d{1,2})?|\.\d{1,2})$/;
const SIGNED_AMOUNT = /^-?(\d+(\.\d{1,2})?|\.\d{1,2})$/;

function parseAmount(
	text: string,
	label: string,
	options: AmountRangeOptions
): { value: number | null; error: string | null } {
	const trimmed = text.trim();
	if (!trimmed) return { value: null, error: null };

	const pattern = options.allowNegative ? SIGNED_AMOUNT : NON_NEGATIVE_AMOUNT;
	if (!pattern.test(trimmed)) {
		return {
			value: null,
			error: `${label} must be a number with at most two decimal places.`,
		};
	}

	const value = Number(trimmed);
	if (!Number.isFinite(value)) {
		return { value: null, error: `${label} must be a valid number.` };
	}

	const minimum = options.min ?? (options.allowNegative ? null : 0);
	if (minimum !== null && value < minimum) {
		return { value: null, error: `${label} cannot be less than ${minimum}.` };
	}

	if (options.max !== undefined && value > options.max) {
		return { value: null, error: `${label} cannot be greater than ${options.max}.` };
	}

	return { value, error: null };
}

export function validateKeyword(keyword: string): string | null {
	return keyword.trim().length > 100
		? "Search text cannot exceed 100 characters."
		: null;
}

export function validateDateRange(
	from: string,
	to: string,
	{ required = false }: { required?: boolean } = {}
): string | null {
	if (Boolean(from) !== Boolean(to) || (required && !from && !to)) {
		return "Choose both a start and an end date.";
	}
	if (from && to && from > to) {
		return "The start date must be on or before the end date.";
	}
	return null;
}

export function validateMonthRange(
	month: string,
	startMonth: string,
	endMonth: string
): string | null {
	if (month && (startMonth || endMonth)) {
		return "Choose either one month or a month range, not both.";
	}
	if (startMonth && endMonth && startMonth > endMonth) {
		return "Start month cannot be after end month.";
	}
	return null;
}

export function validateAmountRange(
	minText: string,
	maxText: string,
	label: string,
	options: AmountRangeOptions = {}
): string | null {
	const minimum = parseAmount(minText, `${label} minimum`, options);
	if (minimum.error) return minimum.error;

	const maximum = parseAmount(maxText, `${label} maximum`, options);
	if (maximum.error) return maximum.error;

	if (
		minimum.value !== null &&
		maximum.value !== null &&
		minimum.value > maximum.value
	) {
		return `${label} minimum cannot be greater than its maximum.`;
	}

	return null;
}
