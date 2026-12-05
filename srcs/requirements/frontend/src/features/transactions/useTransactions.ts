
import { useCallback, useEffect, useState } from "react";
import { transactionService } from "./transactionService";
import type {
  Transaction,
  CreateTransactionDto,
  UpdateTransactionDto,
} from "./types";

export function useTransactions() {
  const [transactions, setTransactions] = useState<Transaction[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const refresh = useCallback(async () => {
    setIsLoading(true);
    setError(null);

    try {
      const data = await transactionService.getAll();
      setTransactions(data);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Something went wrong");
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    let cancelled = false;

    const loadInitialTransactions = async () => {
      try {
        const data = await transactionService.getAll();

        if (!cancelled) {
          setTransactions(data);
        }
      } catch (e) {
        if (!cancelled) {
          setError(
            e instanceof Error ? e.message : "Something went wrong"
          );
        }
      } finally {
        if (!cancelled) {
          setIsLoading(false);
        }
      }
    };

    void loadInitialTransactions();

    return () => {
      cancelled = true;
    };
  }, []);

  const create = async (dto: CreateTransactionDto) => {
    await transactionService.create(dto);
    await refresh();
  };

  const update = async (id: number, dto: UpdateTransactionDto) => {
    await transactionService.update(id, dto);
    await refresh();
  };

  const remove = async (id: number) => {
    await transactionService.remove(id);
    await refresh();
  };

  return { transactions, isLoading, error, create, update, remove };
}
