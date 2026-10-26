// features/transactions/types.ts
export type TransactionType = "income" | "expense";

// Backend: TransactionDto
export interface Transaction {
  id: number;
  name: string | null;      // description
  categoryId: number;
  categoryName: string;
  amount: number;           // decimal -> number
  date: string;             // DateOnly -> "YYYY-MM-DD"
  type: TransactionType | null;
}

// Backend: CreateTransactionDto
export interface CreateTransactionDto {
  name?: string | null;
  categoryName: string;
  amount: number;
  date: string;             // "YYYY-MM-DD"
  type: TransactionType;
}

// Backend: UpdateTransactionDto (same shape as create)
export type UpdateTransactionDto = CreateTransactionDto;