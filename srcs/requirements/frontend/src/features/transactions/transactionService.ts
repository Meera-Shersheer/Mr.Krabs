// features/transactions/transactionService.ts
import { http } from "../../api/http";
import type { PaginatedResult } from "../../api/pagination";
import { toQueryString } from "../../api/query";
import type {
	Transaction,
	CreateTransactionDto,
	UpdateTransactionDto,
	TransactionSearchRequest,
} from "./types";

const base = (workspaceId: number) => `/workspaces/${workspaceId}/transactions`;

export const transactionService = {
	getAll: (workspaceId: number) => http<Transaction[]>(base(workspaceId)),

	search: (workspaceId: number, request: TransactionSearchRequest) =>
		http<PaginatedResult<Transaction>>(
			`${base(workspaceId)}/search?${toQueryString(request)}`
		),

	getById: (workspaceId: number, id: number) =>
		http<Transaction>(`${base(workspaceId)}/${id}`),

	create: (workspaceId: number, dto: CreateTransactionDto) =>
		http<Transaction>(base(workspaceId), {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	update: (workspaceId: number, id: number, dto: UpdateTransactionDto) =>
		http<Transaction | void>(`${base(workspaceId)}/${id}`, {
			method: "PUT",
			body: JSON.stringify(dto),
		}),

	remove: (workspaceId: number, id: number, rowVersion: string) => {
		const params = new URLSearchParams({ rowVersion });
		return http<void>(`${base(workspaceId)}/${id}?${params.toString()}`, {
			method: "DELETE",
		});
	},
};
