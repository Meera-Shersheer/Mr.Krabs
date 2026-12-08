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

const INCOME_COLOR = "#2f855a";
const EXPENSE_COLOR = "#c53030";
const BALANCE_COLOR = "#2b6cb0";
const CATEGORY_COLORS = [
	"#2b6cb0",
	"#2f855a",
	"#b7791f",
	"#c53030",
	"#805ad5",
	"#dd6b20",
	"#319795",
	"#d53f8c",
	"#4a5568",
	"#38a169",
];

interface IncomeExpenseChartProps {
	periods: DashboardPeriod[];
	granularity: DashboardGranularity;
}

export function IncomeExpenseChart({
	periods,
	granularity,
}: IncomeExpenseChartProps) {
	if (periods.length === 0) {
		return <p data-pdf-section>No income or expenses in this period.</p>;
	}

	const data = periods.map((period) => ({
		period: formatDateOnly(period.startDate),
		income: period.income,
		expense: period.expense,
	}));

	return (
		<figure data-pdf-section>
			<figcaption>Income vs expenses by {granularity}</figcaption>
			<ResponsiveContainer width="100%" height={320}>
				<BarChart data={data} accessibilityLayer>
					<CartesianGrid strokeDasharray="3 3" />
					<XAxis dataKey="period" interval="preserveStartEnd" />
					<YAxis width={90} />
					<Tooltip formatter={(value) => formatMoney(Number(value))} />
					<Legend />
					<Bar
						dataKey="income"
						name="Income"
						fill={INCOME_COLOR}
						isAnimationActive={false}
					/>
					<Bar
						dataKey="expense"
						name="Expenses"
						fill={EXPENSE_COLOR}
						isAnimationActive={false}
					/>
				</BarChart>
			</ResponsiveContainer>

			<details>
				<summary>View income and expense data</summary>
				<table>
					<thead>
						<tr>
							<th>Period</th>
							<th>Income</th>
							<th>Expenses</th>
						</tr>
					</thead>
					<tbody>
						{periods.map((period) => (
							<tr key={`${period.startDate}-${period.endDate}`}>
								<td>
									{formatDateOnly(period.startDate)} –{" "}
									{formatDateOnly(period.endDate)}
								</td>
								<td>{formatMoney(period.income)}</td>
								<td>{formatMoney(period.expense)}</td>
							</tr>
						))}
					</tbody>
				</table>
			</details>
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
		return <p data-pdf-section>No expenses by category in this period.</p>;
	}

	return (
		<figure data-pdf-section>
			<figcaption>Expenses by category</figcaption>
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
					/>
					<Legend />
				</PieChart>
			</ResponsiveContainer>

			<details>
				<summary>View category spending data</summary>
				<table>
					<thead>
						<tr>
							<th>Category</th>
							<th>Expenses</th>
							<th>Percentage</th>
						</tr>
					</thead>
					<tbody>
						{categories.map((category) => (
							<tr key={category.categoryId}>
								<td>{category.name}</td>
								<td>{formatMoney(category.expense)}</td>
								<td>{category.percentage}%</td>
							</tr>
						))}
					</tbody>
				</table>
			</details>
		</figure>
	);
}

interface RunningBalanceChartProps {
	points: BalancePoint[];
}

export function RunningBalanceChart({ points }: RunningBalanceChartProps) {
	if (points.length === 0) {
		return <p data-pdf-section>No running balance data in this period.</p>;
	}

	const data = points.map((point) => ({
		date: formatDateOnly(point.date),
		balance: point.balance,
	}));

	return (
		<figure data-pdf-section>
			<figcaption>Running balance</figcaption>
			<ResponsiveContainer width="100%" height={320}>
				<AreaChart data={data} accessibilityLayer>
					<defs>
						<linearGradient id="dashboard-running-balance" x1="0" y1="0" x2="0" y2="1">
							<stop offset="5%" stopColor={BALANCE_COLOR} stopOpacity={0.35} />
							<stop offset="95%" stopColor={BALANCE_COLOR} stopOpacity={0.02} />
						</linearGradient>
					</defs>
					<CartesianGrid strokeDasharray="3 3" />
					<XAxis dataKey="date" interval="preserveStartEnd" />
					<YAxis width={90} />
					<Tooltip formatter={(value) => formatMoney(Number(value))} />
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

			<details>
				<summary>View running balance data</summary>
				<table>
					<thead>
						<tr>
							<th>Date</th>
							<th>Balance</th>
						</tr>
					</thead>
					<tbody>
						{points.map((point) => (
							<tr key={point.date}>
								<td>{formatDateOnly(point.date)}</td>
								<td>{formatMoney(point.balance)}</td>
							</tr>
						))}
					</tbody>
				</table>
			</details>
		</figure>
	);
}
