// features/categories/types.ts

// Backend: CategoryDto
export interface Category {
	id: number;
	workspaceId: number;
	createdByUserId: string;
	name: string;
}

// Backend: CreateCategoryDto
export interface CreateCategoryDto {
	name: string;
}

// Backend: UpdateCategoryDto (same shape as create)
export type UpdateCategoryDto = CreateCategoryDto;
