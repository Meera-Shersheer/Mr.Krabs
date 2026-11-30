export interface Category {
	id: number;
	workspaceId: number;
	createdByUserId: string;
	name: string;
	rowVersion: string;
}

export interface CreateCategoryDto {
	name: string;
}

export interface UpdateCategoryDto extends CreateCategoryDto {
	rowVersion: string;
}
