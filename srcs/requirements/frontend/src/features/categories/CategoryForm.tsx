import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Alert, Button, Field, Input } from "../../components/ui/Primitives";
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
		<form onSubmit={handleSubmit} className="space-y-4">
			<Field
				label="Name"
				htmlFor="category-name"
				hint="Use a short label like Groceries, Rent or Fun money."
			>
				<Input
					id="category-name"
					value={name}
					onChange={(e) => setName(e.target.value)}
					placeholder="Groceries"
				/>
			</Field>

			{error && <Alert tone="error">{error}</Alert>}

			<div className="flex flex-wrap gap-2">
				<Button type="submit" isLoading={isSaving}>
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
