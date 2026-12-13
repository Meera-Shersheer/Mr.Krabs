import { http, httpDownload } from "../../api/http";
import type {
	CreatedGdprRequest,
	DeleteAccountResponse,
	ExportFormat,
	GdprPurpose,
	GdprRequest,
} from "./types";

export const gdprService = {
	listRequests: () => http<GdprRequest[]>("/privacy/export-requests?page=1"),

	requestExport: (purpose: Extract<GdprPurpose, "personal" | "financial">, format: ExportFormat) =>
		http<CreatedGdprRequest>("/privacy/export-requests", {
			method: "POST",
			body: JSON.stringify({ purpose, format }),
		}),

	requestAccountDeletion: () =>
		http<CreatedGdprRequest>("/privacy/account/deletion-requests", {
			method: "POST",
		}),

	download: (request: GdprRequest) => {
		const params = new URLSearchParams({ requestId: request.id });
		if (request.purpose === "financial") {
			params.set("format", request.format);
		}

		const path =
			request.purpose === "personal"
				? `/privacy/personal-data?${params.toString()}`
				: `/privacy/export?${params.toString()}`;
		return httpDownload(path);
	},

	deleteAccount: (requestId: string, password: string) => {
		const params = new URLSearchParams({ requestId });
		return http<DeleteAccountResponse>(`/privacy/account?${params.toString()}`, {
			method: "DELETE",
			body: JSON.stringify({ confirm: true, password }),
		});
	},
};
