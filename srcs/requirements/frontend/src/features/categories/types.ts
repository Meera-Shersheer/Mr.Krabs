export interface Category {
	id: number;
	workspaceId: number;
	createdByUserId: string;
	name: string;
}

export interface CreateCategoryDto {
	name: string;
}

export type UpdateCategoryDto = CreateCategoryDto;
