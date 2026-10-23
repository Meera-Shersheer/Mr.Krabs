// features/transactions/transactionService.ts
import { http } from "../../api/http";
import type { Transaction, CreateTransactionDto, UpdateTransactionDto } from "./types";

const BASE = "/transactions";

export const transactionService = {
	getAll: () => http<Transaction[]>(BASE),

	getById: (id: number) => http<Transaction>(`${BASE}/${id}`),

	create: (dto: CreateTransactionDto) =>
		http<Transaction>(BASE, {
			method: "POST",
			body: JSON.stringify(dto)
		}),

	update: (id: number, dto: UpdateTransactionDto) =>
		http<Transaction | void>(`${BASE}/${id}`, {
			method: "PUT",
			body: JSON.stringify(dto)
		}),

	remove: (id: number) => http<void>(`${BASE}/${id}`, {
		method: "DELETE"
	}),
};