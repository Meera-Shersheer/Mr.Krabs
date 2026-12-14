export type GdprPurpose = "personal" | "financial" | "deletion";
export type GdprFormat = "json" | "csv" | "none";
export type ExportFormat = Exclude<GdprFormat, "none">;

export interface GdprRequest {
	id: string;
	purpose: GdprPurpose;
	format: GdprFormat;
	status: string;
	workspaceId: number | null;
	startDate: string | null;
	endDate: string | null;
	categoryId: number | null;
	submittedAt: string;
	decidedAt: string | null;
	expiresAt: string | null;
	downloadedAt: string | null;
}

export interface CreatedGdprRequest {
	id: string;
	status: string;
}

export interface DeleteAccountResponse {
	message: string;
}
