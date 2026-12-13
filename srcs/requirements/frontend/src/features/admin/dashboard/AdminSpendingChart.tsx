
import {
  Cell,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
} from "recharts";
import { formatMoney } from "../../../lib/format";
import type { AdminDashboardSpending } from "./types";

interface Props {
  spending: AdminDashboardSpending;
}

export function AdminSpendingChart({ spending }: Props) {
  const data = [
    ...spending.categories,
    ...(spending.others
      ? [{
          name: "Others",
          amount: spending.others.amount,
          percentage: spending.others.percentage,
        }]
      : []),
  ];

  if (data.length === 0 || spending.totalExpenses <= 0) {
    return <p>No expense data is available yet.</p>;
  }

  return (
    <section>
      <h3>Platform spending by category</h3>
      <p>Total expenses: {formatMoney(spending.totalExpenses)}</p>

      <div style={{ width: "100%", height: 320 }}>
        <ResponsiveContainer>
          <PieChart>
            <Pie
              data={data}
              dataKey="amount"
              nameKey="name"
              cx="50%"
              cy="50%"
              outerRadius={105}
              label={({ name, percent }) =>
                `${name}: ${((percent ?? 0) * 100).toFixed(1)}%`
              }
            >
              {data.map((item, index) => (
                <Cell key={`${item.name}-${index}`} />
              ))}
            </Pie>
            <Tooltip
              formatter={(value) => formatMoney(Number(value))}
            />
          </PieChart>
        </ResponsiveContainer>
      </div>

      <ul>
        {data.map((item) => (
          <li key={item.name}>
            {item.name}: {formatMoney(item.amount)}
            {" "}({item.percentage.toFixed(2)}%)
          </li>
        ))}
      </ul>
    </section>
  );
}
