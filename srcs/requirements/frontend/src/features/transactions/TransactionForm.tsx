import { useState } from "react";
import type { Transaction, CreateTransactionDto, TransactionType } from "./types";

interface Props {
	onSubmit: (dto: CreateTransactionDto) => Promise<void>;
	initialValues?: Transaction;   // NEW: filled in when editing
	submitLabel?: string;          // NEW: button text
	onCancel?: () => void;         // NEW: lets the user stop editing
}

export function TransactionForm({
	onSubmit,
	initialValues,
	submitLabel = "Add transaction",
	onCancel,
}: Props) {
	const [name, setName] = useState(initialValues?.name ?? "");
	const [categoryName, setCategoryName] = useState(initialValues?.categoryName ?? "");
	const [amount, setAmount] = useState(initialValues ? String(initialValues.amount) : "");
	const [date, setDate] = useState(initialValues?.date ?? "");
	const [type, setType] = useState<TransactionType>(
		(initialValues?.type?.toLowerCase() as TransactionType) ?? "expense"
	);
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		if (!categoryName.trim() || !amount || !date) {
			setError("Please fill in category, amount and date.");
			return;
		}

		const numericAmount = Number(amount);
		if (Number.isNaN(numericAmount) || numericAmount <= 0) {
			setError("Amount must be a number greater than 0.");
			return;
		}

		setIsSaving(true);
		try {
			await onSubmit({
				name: name.trim() || null,
				categoryName: categoryName.trim(),
				amount: numericAmount,
				date,
				type,
			});
			// clear the form after success
			if (!initialValues) {
				setName("");
				setCategoryName("");
				setAmount("");
				setDate("");
				setType("expense");
			}
		} catch (err) {
			setError(err instanceof Error ? err.message : "Something went wrong");
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit}>
			<div>
				<label>Description</label>
				<input value={name} onChange={(e) => setName(e.target.value)} />
			</div>

			<div>
				<label>Category</label>
				<input value={categoryName} onChange={(e) => setCategoryName(e.target.value)} />
			</div>

			<div>
				<label>Amount</label>
				<input
					type="number"
					step="0.01"
					value={amount}
					onChange={(e) => setAmount(e.target.value)}
				/>
			</div>

			<div>
				<label>Date</label>
				<input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
			</div>

			<div>
				<label>Type</label>
				<select value={type} onChange={(e) => setType(e.target.value as TransactionType)}>
					<option value="expense">Expense</option>
					<option value="income">Income</option>
				</select>
			</div>

			{error && <p style={{ color: "red" }}>{error}</p>}

			<button type="submit" disabled={isSaving}>
				{isSaving ? "Saving..." : submitLabel}
			</button>
			{onCancel && (
				<button type="button" onClick={onCancel}>
					Cancel
				</button>
			)}
		</form>
	);
}