import { useState } from "react";
import { useTransactions } from "./useTransactions";
import { TransactionForm } from "./transactionForm";
import type { Transaction, CreateTransactionDto } from "./types";

export function TransactionsPage() {
  const { transactions, isLoading, error, create, update, remove } = useTransactions();
  const [editing, setEditing] = useState<Transaction | null>(null);

  const handleUpdate = async (dto: CreateTransactionDto) => {
    if (!editing) return;
    await update(editing.id, dto);
    setEditing(null); // close the edit form after saving
  };

  return (
    <div>
      {editing ? (
        <>
          <h2>Edit transaction</h2>
          <TransactionForm
            key={editing.id}
            initialValues={editing}
            onSubmit={handleUpdate}
            submitLabel="Save changes"
            onCancel={() => setEditing(null)}
          />
        </>
      ) : (
        <>
          <h2>Add transaction</h2>
          <TransactionForm onSubmit={create} />
        </>
      )}

      <h2>Transactions</h2>
      {isLoading && <p>Loading...</p>}
      {error && <p>Error: {error}</p>}

      <ul>
        {transactions.map((t) => (
          <li key={t.id}>
            {t.name} - {t.categoryName} - {t.amount} - {t.date}
            <button onClick={() => setEditing(t)}>Edit</button>
            <button onClick={() => remove(t.id)}>Delete</button>
          </li>
        ))}
      </ul>
    </div>
  );
}