import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import type { Category, CreateCategoryDto } from "./types";

interface Props {
	onSubmit: (dto: CreateCategoryDto) => Promise<void>;
	initialValues?: Category;
	submitLabel?: string;
	onCancel?: () => void;
}

export function CategoryForm({
	onSubmit,
	initialValues,
	submitLabel = "Add category",
	onCancel,
}: Props) {
	const [name, setName] = useState(initialValues?.name ?? "");
	const [isSaving, setIsSaving] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setError(null);

		const trimmed = name.trim();
		if (trimmed.length < 2 || trimmed.length > 100) {
			setError("Category name must be between 2 and 100 characters.");
			return;
		}

		setIsSaving(true);
		try {
			await onSubmit({ name: trimmed });
			if (!initialValues) setName("");
		} catch (err) {
			setError(getFriendlyErrorMessage(err));
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit}>
			<div>
				<label htmlFor="category-name">Name</label>
				<input
					id="category-name"
					value={name}
					onChange={(e) => setName(e.target.value)}
				/>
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
