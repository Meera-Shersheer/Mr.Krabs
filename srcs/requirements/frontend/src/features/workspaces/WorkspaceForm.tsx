import { useState } from "react";
import { getFriendlyErrorMessage } from "../../api/http";
import { Alert, Button, Field, Input } from "../../components/ui/Primitives";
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
		if (trimmed.length < 1 || trimmed.length > 100) {
			setError("Workspace name is required and must be 100 characters or fewer.");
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
				label="Workspace name"
				htmlFor="workspace-name"
				hint="Something recognisable, like Krusty Krab HQ."
			>
				<Input
					id="workspace-name"
					required
					maxLength={100}
					value={name}
					onChange={(e) => setName(e.target.value)}
					placeholder="Krusty Krab HQ"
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
