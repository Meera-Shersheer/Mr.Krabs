import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Alert, Button, Field, Input, Select } from "../../components/ui/Primitives";
import { todayLocalISO } from "../../lib/format";
import type { Category } from "../categories/types";
import type { Transaction, CreateTransactionDto, TransactionType } from "./types";

interface Props {
	categories: Category[];
	onSubmit: (dto: CreateTransactionDto) => Promise<void>;
	initialValues?: Transaction;
	submitLabel?: string;
	onCancel?: () => void;
}

export function TransactionForm({
	categories,
	onSubmit,
	initialValues,
	submitLabel = "Add transaction",
	onCancel,
}: Props) {
	const [name, setName] = useState(initialValues?.name ?? "");
	const [categoryName, setCategoryName] = useState(initialValues?.categoryName ?? "");
	const [amount, setAmount] = useState(initialValues ? String(initialValues.amount) : "");
	const [date, setDate] = useState(initialValues?.date ?? todayLocalISO());
	const [type, setType] = useState<TransactionType>(initialValues?.type ?? "Expense");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		const trimmedName = name.trim();
		if (trimmedName.length < 2 || trimmedName.length > 100) {
			setError("Description must be between 2 and 100 characters.");
			return;
		}

		if (!categoryName) {
			setError("Please pick a category.");
			return;
		}

		const numericAmount = Number(amount);
		if (Number.isNaN(numericAmount) || numericAmount <= 0) {
			setError("Amount must be a number greater than 0.");
			return;
		}

		if (!date) {
			setError("Please pick a date.");
			return;
		}

		if (date > todayLocalISO()) {
			setError("Transaction date cannot be in the future.");
			return;
		}

		setIsSaving(true);
		try {
			await onSubmit({
				name: trimmedName,
				categoryName,
				amount: numericAmount,
				date,
				type,
				timeZoneId: Intl.DateTimeFormat().resolvedOptions().timeZone,
			});
			if (!initialValues) {
				setName("");
				setCategoryName("");
				setAmount("");
				setDate(todayLocalISO());
				setType("Expense");
			}
		} catch (err) {
			setError(getFriendlyErrorMessage(err));
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit} className="space-y-4">
			<div className="grid gap-4 sm:grid-cols-2">
				<Field label="Description" htmlFor="transaction-name" className="sm:col-span-2">
					<Input
						id="transaction-name"
						value={name}
						onChange={(e) => setName(e.target.value)}
						placeholder="Krabby Patty ingredients"
					/>
				</Field>

				<Field label="Category" htmlFor="transaction-category">
					<Select
						id="transaction-category"
						value={categoryName}
						onChange={(e) => setCategoryName(e.target.value)}
					>
						<option value="">Select a category</option>
						{categories.map((category) => (
							<option key={category.id} value={category.name}>
								{category.name}
							</option>
						))}
					</Select>
				</Field>

				<Field label="Amount" htmlFor="transaction-amount">
					<Input
						id="transaction-amount"
						type="number"
						step="0.01"
						value={amount}
						onChange={(e) => {
							const value = e.target.value;
							if (/^\d*\.?\d{0,2}$/.test(value)) setAmount(value);
						}}
						placeholder="0.00"
					/>
				</Field>

				<Field label="Date" htmlFor="transaction-date">
					<Input
						id="transaction-date"
						type="date"
						max={todayLocalISO()}
						value={date}
						onChange={(e) => setDate(e.target.value)}
					/>
				</Field>

				<Field label="Type" htmlFor="transaction-type">
					<Select
						id="transaction-type"
						value={type}
						onChange={(e) => setType(e.target.value as TransactionType)}
					>
						<option value="Expense">Expense</option>
						<option value="Income">Income</option>
					</Select>
				</Field>
			</div>

			{name && (
				<p className="text-xs text-ink-500">
					{type === "Income"
						? "Money coming in — shown in green."
						: "Money going out — shown in red."}
				</p>
			)}

			{categories.length === 0 && (
				<Alert tone="warning">
					Create a category first — every transaction belongs to one.
				</Alert>
			)}

			{error && <Alert tone="error">{error}</Alert>}

			<div className="flex flex-wrap gap-2">
				<Button
					type="submit"
					isLoading={isSaving}
					disabled={categories.length === 0}
				>
					{isSaving ? "Saving..." : submitLabel}
				</Button>
				{onCancel && (
					<Button type="button" variant="secondary" onClick={onCancel}>
						Cancel
					</Button>
				)}
			</div>
		</form>
	);
}
