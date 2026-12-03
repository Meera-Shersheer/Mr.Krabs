import { useCallback, useEffect, useState } from "react";
import { ApiError, getFriendlyErrorMessage } from "../../api/http";
import { categoryService } from "./categoryService";
import type { Category, CreateCategoryDto, UpdateCategoryDto } from "./types";

/**
 * Categories of the active workspace. Mutations throw so the form can show the
 * backend message (for example "Category already exists.").
 */
export function useCategories(workspaceId: number | null) {
	const [categories, setCategories] = useState<Category[]>([]);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);

	const refresh = useCallback(async () => {
		if (workspaceId == null) {
			setCategories([]);
			setIsLoading(false);
			return;
		}
		setIsLoading(true);
		setError(null);
		try {
			setCategories(await categoryService.getAll(workspaceId));
		} catch (e) {
			setError(getFriendlyErrorMessage(e));
		} finally {
			setIsLoading(false);
		}
	}, [workspaceId]);

	useEffect(() => {
		refresh();
	}, [refresh]);

	const create = async (dto: CreateCategoryDto) => {
		if (workspaceId == null) return;
		try {
			await categoryService.create(workspaceId, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const update = async (id: number, dto: UpdateCategoryDto) => {
		if (workspaceId == null) return;
		try {
			await categoryService.update(workspaceId, id, dto);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	const remove = async (id: number, rowVersion: string) => {
		if (workspaceId == null) return;
		setError(null);
		try {
			await categoryService.remove(workspaceId, id, rowVersion);
			await refresh();
		} catch (e) {
			if (e instanceof ApiError && e.status === 404) await refresh();
			throw e;
		}
	};

	return { categories, isLoading, error, refresh, create, update, remove };
}
