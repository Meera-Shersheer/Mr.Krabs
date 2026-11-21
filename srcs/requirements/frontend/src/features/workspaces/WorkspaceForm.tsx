import { useState } from "react";
import type { CreateWorkspaceDto, Workspace } from "./types";

interface Props {
	onSubmit: (dto: CreateWorkspaceDto) => Promise<void>;
	initialValues?: Workspace;
	submitLabel?: string;
	onCancel?: () => void;
}

export function WorkspaceForm({
	onSubmit,
	initialValues,
	submitLabel = "Create workspace",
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
			setError("Workspace name must be between 2 and 100 characters.");
			return;
		}

		setIsSaving(true);
		try {
			await onSubmit({ name: trimmed });
			if (!initialValues) setName("");
		} catch (err) {
			setError(err instanceof Error ? err.message : "Something went wrong");
		} finally {
			setIsSaving(false);
		}
	};

	return (
		<form onSubmit={handleSubmit}>
			<div>
				<label htmlFor="workspace-name">Name</label>
				<input
					id="workspace-name"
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
