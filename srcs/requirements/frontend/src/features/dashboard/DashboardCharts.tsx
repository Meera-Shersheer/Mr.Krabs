import {
	Area,
	AreaChart,
	Bar,
	BarChart,
	CartesianGrid,
	Cell,
	Legend,
	Pie,
	PieChart,
	ResponsiveContainer,
	Tooltip,
	XAxis,
	YAxis,
} from "recharts";
import { formatDateOnly, formatMoney } from "../../lib/format";
import type {
	BalancePoint,
	CategoryTotal,
	DashboardGranularity,
	DashboardPeriod,
} from "./types";

/*
 * Charts use literal hex values (Recharts needs real colours, not CSS
 * variables). They mirror the Tailwind tokens in `index.css`:
 * money-600, danger-600, info-600, brand-500, info-500, warning-500 …
 */
const INCOME_COLOR = "#0f9d6e";
const EXPENSE_COLOR = "#d92d20";
const BALANCE_COLOR = "#1570ef";
const GRID_COLOR = "#e2e8f0";
const AXIS_COLOR = "#64748b";
const CATEGORY_COLORS = [
	"#1570ef",
	"#0f9d6e",
	"#f4c430",
	"#d92d20",
	"#7c5cff",
	"#f79009",
	"#0e9aa7",
	"#d4449a",
	"#475569",
	"#2e90fa",
];

const tooltipStyle = {
	borderRadius: "0.75rem",
	border: `1px solid ${GRID_COLOR}`,
	boxShadow: "0 12px 32px -18px rgb(14 29 53 / 0.4)",
	fontSize: "0.8rem",
};

interface IncomeExpenseChartProps {
	periods: DashboardPeriod[];
	granularity: DashboardGranularity;
}

export function IncomeExpenseChart({
	periods,
	granularity,
}: IncomeExpenseChartProps) {
	if (periods.length === 0) {
		return (
			<p data-pdf-section className="rounded-xl bg-sand-50 p-4 text-sm">
				No income or expenses in this period.
			</p>
		);
	}

	const data = periods.map((period) => ({
		period: formatDateOnly(period.startDate),
		income: period.income,
		expense: period.expense,
	}));

	return (
		<figure data-pdf-section>
			<figcaption className="mb-4 font-display text-base font-semibold text-ink-800">
				Income vs expenses by {granularity}
			</figcaption>
			<ResponsiveContainer width="100%" height={320}>
				<BarChart data={data} accessibilityLayer>
					<CartesianGrid strokeDasharray="3 3" stroke={GRID_COLOR} />
					<XAxis
						dataKey="period"
						interval="preserveStartEnd"
						tick={{ fill: AXIS_COLOR, fontSize: 12 }}
						tickLine={false}
					/>
					<YAxis
						width={90}
						tick={{ fill: AXIS_COLOR, fontSize: 12 }}
						tickLine={false}
					/>
					<Tooltip
						formatter={(value) => formatMoney(Number(value))}
						contentStyle={tooltipStyle}
					/>
					<Legend />
					<Bar
						dataKey="income"
						name="Income"
						fill={INCOME_COLOR}
						radius={[6, 6, 0, 0]}
						isAnimationActive={false}
					/>
					<Bar
						dataKey="expense"
						name="Expenses"
						fill={EXPENSE_COLOR}
						radius={[6, 6, 0, 0]}
						isAnimationActive={false}
					/>
				</BarChart>
			</ResponsiveContainer>
		</figure>
	);
}

interface ExpensesByCategoryChartProps {
	categories: CategoryTotal[];
}

export function ExpensesByCategoryChart({
	categories,
}: ExpensesByCategoryChartProps) {
	if (categories.length === 0) {
		return (
			<p data-pdf-section className="rounded-xl bg-sand-50 p-4 text-sm">
				No expenses by category in this period.
			</p>
		);
	}

	return (
		<figure data-pdf-section>
			<figcaption className="mb-4 font-display text-base font-semibold text-ink-800">
				Expenses by category
			</figcaption>
			<ResponsiveContainer width="100%" height={340}>
				<PieChart accessibilityLayer>
					<Pie
						data={categories}
						dataKey="expense"
						nameKey="name"
						cx="50%"
						cy="50%"
						innerRadius={60}
						outerRadius={110}
						paddingAngle={2}
						isAnimationActive={false}
					>
						{categories.map((category, index) => (
							<Cell
								key={category.categoryId}
								fill={CATEGORY_COLORS[index % CATEGORY_COLORS.length]}
							/>
						))}
					</Pie>
					<Tooltip
						formatter={(value, name) => [
							formatMoney(Number(value)),
							String(name),
						]}
						contentStyle={tooltipStyle}
					/>
					<Legend />
				</PieChart>
			</ResponsiveContainer>
		</figure>
	);
}

interface RunningBalanceChartProps {
	points: BalancePoint[];
}

export function RunningBalanceChart({ points }: RunningBalanceChartProps) {
	if (points.length === 0) {
		return (
			<p data-pdf-section className="rounded-xl bg-sand-50 p-4 text-sm">
				No running balance data in this period.
			</p>
		);
	}

	const data = points.map((point) => ({
		date: formatDateOnly(point.date),
		balance: point.balance,
	}));

	return (
		<figure data-pdf-section>
			<figcaption className="mb-4 font-display text-base font-semibold text-ink-800">
				Running balance
			</figcaption>
			<ResponsiveContainer width="100%" height={320}>
				<AreaChart data={data} accessibilityLayer>
					<defs>
						<linearGradient
							id="dashboard-running-balance"
							x1="0"
							y1="0"
							x2="0"
							y2="1"
						>
							<stop offset="5%" stopColor={BALANCE_COLOR} stopOpacity={0.35} />
							<stop offset="95%" stopColor={BALANCE_COLOR} stopOpacity={0.02} />
						</linearGradient>
					</defs>
					<CartesianGrid strokeDasharray="3 3" stroke={GRID_COLOR} />
					<XAxis
						dataKey="date"
						interval="preserveStartEnd"
						tick={{ fill: AXIS_COLOR, fontSize: 12 }}
						tickLine={false}
					/>
					<YAxis
						width={90}
						tick={{ fill: AXIS_COLOR, fontSize: 12 }}
						tickLine={false}
					/>
					<Tooltip
						formatter={(value) => formatMoney(Number(value))}
						contentStyle={tooltipStyle}
					/>
					<Area
						type="monotone"
						dataKey="balance"
						name="Balance"
						stroke={BALANCE_COLOR}
						fill="url(#dashboard-running-balance)"
						isAnimationActive={false}
					/>
				</AreaChart>
			</ResponsiveContainer>
		</figure>
	);
}
