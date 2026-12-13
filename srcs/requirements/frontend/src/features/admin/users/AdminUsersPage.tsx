
import { useCallback, useEffect, useRef, useState } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
import { adminUsersService } from "./adminUsersService";
import type { AdminUser } from "./types";
import {
  Alert,
  Badge,
  Button,
  Card,
  EmptyState,
  Field,
  Input,
  Modal,
  PageHeader,
  Select,
  Spinner,
} from "../../../components/ui/Primitives";

type RoleFilter = "" | "Admin" | "User";

interface UserDraft {
  fullName: string;
  email: string;
  password: string;
  role: "Admin" | "User";
}

const EMPTY_DRAFT: UserDraft = {
  fullName: "",
  email: "",
  password: "",
  role: "User",
};

function formatDate(value: string | null): string {
  if (!value) return "Never";

  const date = new Date(value);

  return Number.isNaN(date.getTime())
    ? "—"
    : date.toLocaleString();
}

export function AdminUsersPage() {
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [search, setSearch] = useState("");
  const [role, setRole] = useState<RoleFilter>("");

  const [isLoading, setIsLoading] = useState(true);
  const [isExporting, setIsExporting] = useState(false);
  const [busyUserId, setBusyUserId] = useState<string | null>(null);

  const [error, setError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [exportError, setExportError] = useState<string | null>(null);

  const [formOpen, setFormOpen] = useState(false);
  const [editingUser, setEditingUser] = useState<AdminUser | null>(null);
  const [draft, setDraft] = useState<UserDraft>(EMPTY_DRAFT);
  const [formError, setFormError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const requestSequence = useRef(0);

const loadUsers = useCallback(async () => {
  const requestId = ++requestSequence.current;

  setIsLoading(true);
  setError(null);

  try {
    const result = await adminUsersService.getUsers(search, role);

    if (requestId !== requestSequence.current) return;

    setUsers(result);
  } catch (err) {
    if (requestId === requestSequence.current) {
      setError(getFriendlyErrorMessage(err));
    }
  } finally {
    if (requestId === requestSequence.current) {
      setIsLoading(false);
    }
  }
}, [search, role]);

useEffect(() => {
  const timeout = window.setTimeout(() => {
    void loadUsers();
  }, 250);

  return () => window.clearTimeout(timeout);
}, [loadUsers]);

  const openCreateForm = () => {
    setEditingUser(null);
    setDraft(EMPTY_DRAFT);
    setFormError(null);
    setFormOpen(true);
  };

  const openEditForm = (user: AdminUser) => {
    setEditingUser(user);
    setDraft({
      fullName: user.name,
      email: user.email ?? "",
      password: "",
      role: user.role,
    });
    setFormError(null);
    setFormOpen(true);
  };

  const closeForm = () => {
    if (isSaving) return;

    setFormOpen(false);
    setEditingUser(null);
    setDraft(EMPTY_DRAFT);
    setFormError(null);
  };

  const handleSaveUser = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setIsSaving(true);
    setFormError(null);

    try {
      if (editingUser) {
        await adminUsersService.updateUser(editingUser.userId, {
          fullName: draft.fullName.trim(),
          email: draft.email.trim(),
        });
      } else {
        await adminUsersService.createUser({
          fullName: draft.fullName.trim(),
          email: draft.email.trim(),
          password: draft.password,
          role: draft.role,
        });
      }

      setFormOpen(false);
      setEditingUser(null);
      setDraft(EMPTY_DRAFT);
      await loadUsers();
    } catch (err) {
      setFormError(getFriendlyErrorMessage(err));
    } finally {
      setIsSaving(false);
    }
  };

  const runUserAction = async (
    userId: string,
    action: () => Promise<void>,
  ) => {
    setBusyUserId(userId);
    setActionError(null);

    try {
      await action();
      await loadUsers();
    } catch (err) {
      setActionError(getFriendlyErrorMessage(err));
    } finally {
      setBusyUserId(null);
    }
  };

//   const handleRoleChange = (user: AdminUser) => {
//     const nextRole = user.role === "Admin" ? "User" : "Admin";

//     if (
//       !window.confirm(
//         `Change ${user.name}'s role from ${user.role} to ${nextRole}?`,
//       )
//     ) {
//       return;
//     }

//     void runUserAction(user.userId, async () => {
//       await adminUsersService.updateRole(user.userId, {
//         role: nextRole,
//       });
//     });
//   };

  const handleStatusChange = (user: AdminUser) => {
    const nextStatus =
      user.accountStatus === "Suspended" ? "Active" : "Suspended";

    if (
      !window.confirm(
        `${nextStatus === "Active" ? "Reactivate" : "Suspend"} ${user.name}'s account?`,
      )
    ) {
      return;
    }

    void runUserAction(user.userId, async () => {
      await adminUsersService.updateStatus(user.userId, {
        status: nextStatus,
      });
    });
  };

  const handleBan = (user: AdminUser) => {
    const reason = window.prompt(
      `Enter the reason for banning ${user.name}:`,
    );

    if (reason === null) return;

    if (!reason.trim()) {
      setActionError("A ban reason is required.");
      return;
    }

    if (!window.confirm(`Permanently ban ${user.name}'s account?`)) {
      return;
    }

    void runUserAction(user.userId, async () => {
      await adminUsersService.banUser(user.userId, {
        reason: reason.trim(),
      });
    });
  };

  const handleDelete = (user: AdminUser) => {
    if (
      !window.confirm(
        `Permanently delete ${user.name}'s account and personal workspace data? This cannot be undone. Organization ownership must be transferable.`,
      )
    ) {
      return;
    }

    void runUserAction(user.userId, async () => {
      await adminUsersService.deleteUser(user.userId);
    });
  };

  const handlePasswordReset = (user: AdminUser) => {
    if (
      !window.confirm(
        `Send a password-reset email to ${user.email}?`,
      )
    ) {
      return;
    }

    void runUserAction(user.userId, async () => {
      await adminUsersService.requestPasswordReset(user.userId);
    });
  };

  const handleTwoFactorReset = (user: AdminUser) => {
    const verificationNote = window.prompt(
      `Enter the verification note for resetting 2FA on ${user.name}'s account:`,
    );

    if (verificationNote === null) return;

    if (!verificationNote.trim()) {
      setActionError("A verification note is required.");
      return;
    }

    if (!window.confirm(`Reset two-factor authentication for ${user.name}?`)) {
      return;
    }

    void runUserAction(user.userId, async () => {
      await adminUsersService.resetTwoFactor(user.userId, {
        verificationNote: verificationNote.trim(),
      });
    });
  };

  const handleExport = async () => {
    setIsExporting(true);
    setExportError(null);

    try {
      const { blob, filename } = await adminUsersService.exportUsers();
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");

      anchor.href = url;
      anchor.download = filename ?? "registered-users.csv";

      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();

      window.setTimeout(() => URL.revokeObjectURL(url), 0);
    } catch (err) {
      setExportError(getFriendlyErrorMessage(err));
    } finally {
      setIsExporting(false);
    }
  };

return (
  <div className="space-y-6">
    <PageHeader
      title="User management"
      //description="View and manage registered platform accounts."
      actions={
        <>
          <Button onClick={openCreateForm}>Create user</Button>
          <Button
            variant="secondary"
            onClick={() => void loadUsers()}
            disabled={isLoading}
          >
            {isLoading ? <Spinner /> : "Refresh"}
          </Button>
          <Button
            variant="secondary"
            onClick={() => void handleExport()}
            disabled={isExporting}
          >
            {isExporting ? <Spinner /> : "Export CSV"}
          </Button>
        </>
      }
    />

    <Modal
      open={formOpen}
      title={editingUser ? "Edit user" : "Create user"}
      onClose={closeForm}
    >
      <form
        onSubmit={(event) => void handleSaveUser(event)}
        className="space-y-4"
      >
        <Field label="Full name" htmlFor="user-full-name" required>
          <Input
            id="user-full-name"
            type="text"
            maxLength={100}
            required
            value={draft.fullName}
            onChange={(event) =>
              setDraft((current) => ({
                ...current,
                fullName: event.target.value,
              }))
            }
            className="w-full rounded-xl border border-ink-200 px-3 py-2.5 text-sm outline-none focus:border-money-500 focus:ring-2 focus:ring-money-100"
          />
        </Field>

        <Field label="Email" htmlFor="user-email" required>
          <Input
            id="user-email"
            type="email"
            maxLength={256}
            required
            value={draft.email}
            onChange={(event) =>
              setDraft((current) => ({
                ...current,
                email: event.target.value,
              }))
            }
            className="w-full rounded-xl border border-ink-200 px-3 py-2.5 text-sm outline-none focus:border-money-500 focus:ring-2 focus:ring-money-100"
          />
        </Field>

        {!editingUser && (
          <>
            <Field
              label="Initial password"
              htmlFor="user-password"
              required
              hint="Must contain at least 8 characters."
            >
              <Input
                id="user-password"
                type="password"
                minLength={8}
                maxLength={100}
                required
                value={draft.password}
                onChange={(event) =>
                  setDraft((current) => ({
                    ...current,
                    password: event.target.value,
                  }))
                }
                className="w-full rounded-xl border border-ink-200 px-3 py-2.5 text-sm outline-none focus:border-money-500 focus:ring-2 focus:ring-money-100"
              />
            </Field>

            <Field label="Role" htmlFor="new-user-role">
              <Select
                id="new-user-role"
                value={draft.role}
                onChange={(event) =>
                  setDraft((current) => ({
                    ...current,
                    role: event.target.value as "Admin" | "User",
                  }))
                }
                className="w-full rounded-xl border border-ink-200 bg-white px-3 py-2.5 text-sm outline-none focus:border-money-500 focus:ring-2 focus:ring-money-100"
              >
                <option value="User">User</option>
                <option value="Admin">Admin</option>
              </Select>
            </Field>
          </>
        )}

        {editingUser && (
          <Alert tone="info">
            Changing the email address will require the user to confirm the
            new address again.
          </Alert>
        )}

        {formError && <Alert>{formError}</Alert>}

        <div className="flex justify-end gap-2 border-t border-ink-100 pt-4">
          <Button
            type="button"
            variant="secondary"
            onClick={closeForm}
            disabled={isSaving}
          >
            Cancel
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {isSaving ? "Saving..." : "Save user"}
          </Button>
        </div>
      </form>
    </Modal>

    <Card className="space-y-4">
      <div>
        <h2 className="text-base font-semibold text-ink-900">
          Search and filters
        </h2>
        <p className="mt-1 text-sm text-ink-500">
          Find accounts by name, email, or user ID.
        </p>
      </div>

      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Search users" htmlFor="user-search">
          <Input
            id="user-search"
            type="search"
            value={search}
            onChange={(event) => {
                requestSequence.current += 1;
                setSearch(event.target.value);
              }}
            placeholder="Search by name, email, or user ID"
            className="w-full rounded-xl border border-ink-200 px-3 py-2.5 text-sm outline-none focus:border-money-500 focus:ring-2 focus:ring-money-100"
          />
        </Field>

        <Field label="Role" htmlFor="user-role-filter">
          <Select
            id="user-role-filter"
            value={role}
              onChange={(event) => {
                requestSequence.current += 1;
                setRole(event.target.value as RoleFilter);
              }}
            className="w-full rounded-xl border border-ink-200 bg-white px-3 py-2.5 text-sm outline-none focus:border-money-500 focus:ring-2 focus:ring-money-100"
          >
            <option value="">All roles</option>
            <option value="Admin">Admins</option>
            <option value="User">Users</option>
          </Select>
        </Field>
      </div>
    </Card>

    {error && (
      <Alert title="Unable to load users">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <span>{error}</span>
          <Button
            size="sm"
            variant="secondary"
            onClick={() => void loadUsers()}
          >
            Retry
          </Button>
        </div>
      </Alert>
    )}

    {actionError && <Alert>{actionError}</Alert>}
    {exportError && <Alert>{exportError}</Alert>}

    {!error && !isLoading && users.length === 0 && (
      <EmptyState
        title="No users found"
        description="No accounts match the current search and filters."
      />
    )}

    {users.length > 0 && (
      <Card padding="none" className="overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-ink-100 px-5 py-4">
          <div>
            <h2 className="font-semibold text-ink-900">Platform users</h2>
            <p className="mt-1 text-xs text-ink-500">
              Account details and available administrative actions.
            </p>
          </div>
          <Badge tone="info">
            {users.length} {users.length === 1 ? "user" : "users"}
          </Badge>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full min-w-[1250px] text-left text-sm">
            <thead className="bg-sand-50 text-xs uppercase tracking-wide text-ink-500">
              <tr>
                <th scope="col" className="px-4 py-3 font-semibold">User</th>
                <th scope="col" className="px-4 py-3 font-semibold">Role</th>
                <th scope="col" className="px-4 py-3 font-semibold">Status</th>
                <th scope="col" className="px-4 py-3 font-semibold">Email verified</th>
                <th scope="col" className="px-4 py-3 font-semibold">2FA</th>
                <th scope="col" className="px-4 py-3 font-semibold">Workspaces</th>
                <th scope="col" className="px-4 py-3 font-semibold">Shared goals</th>
                <th scope="col" className="px-4 py-3 font-semibold">Last active</th>
                <th scope="col" className="px-4 py-3 font-semibold">Registered</th>
                <th scope="col" className="px-4 py-3 font-semibold">Actions</th>
              </tr>
            </thead>

            <tbody className="divide-y divide-ink-100">
              {users.map((user) => {
                const isBusy = busyUserId === user.userId;
                const isBanned = user.accountStatus === "Banned";
                const isSuspended = user.accountStatus === "Suspended";

                return (
                  <tr
                    key={user.userId}
                    className="align-top transition hover:bg-sand-50/70"
                  >
                    <td className="px-4 py-4">
                      <p className="font-semibold text-ink-900">
                        {user.name}
                      </p>
                      <p className="mt-1 text-ink-600">
                        {user.email ?? "No email"}
                      </p>
                      <p className="mt-1 max-w-48 truncate text-xs text-ink-400">
                        {user.userId}
                      </p>
                    </td>

                    <td className="px-4 py-4">
                      <Badge tone={user.role === "Admin" ? "gold" : "neutral"}>
                        {user.role}
                      </Badge>
                    </td>

                    <td className="px-4 py-4">
                      <Badge
                        tone={
                          isBanned
                            ? "danger"
                            : isSuspended
                              ? "warning"
                              : "success"
                        }
                      >
                        {user.accountStatus}
                      </Badge>
                    </td>

                    <td className="px-4 py-4">
                      <Badge tone={user.emailConfirmed ? "success" : "warning"}>
                        {user.emailConfirmed ? "Verified" : "Unverified"}
                      </Badge>
                    </td>

                    <td className="px-4 py-4">
                      <Badge tone={user.twoFactorEnabled ? "success" : "neutral"}>
                        {user.twoFactorEnabled ? "Enabled" : "Disabled"}
                      </Badge>
                    </td>

                    <td className="px-4 py-4 tabular-nums">
                      {user.workspaceCount}
                    </td>
                    <td className="px-4 py-4 tabular-nums">
                      {user.sharedGoalCount}
                    </td>
                    <td className="whitespace-nowrap px-4 py-4 text-ink-600">
                      {formatDate(user.lastActiveAt)}
                    </td>
                    <td className="whitespace-nowrap px-4 py-4 text-ink-600">
                      {formatDate(user.createdAt)}
                    </td>

                    <td className="px-4 py-4">
                      <div className="flex min-w-40 flex-wrap gap-2">
                        <Button
                          size="sm"
                          variant="secondary"
                          onClick={() => openEditForm(user)}
                          disabled={isBusy}
                        >
                          Edit
                        </Button>

                        {/* <Button
                          size="sm"
                          variant="secondary"
                          onClick={() => handleRoleChange(user)}
                          disabled={isBusy || isBanned}
                        >
                          {user.role === "Admin" ? "Demote" : "Promote"}
                        </Button> */}

                        {!isBanned && (
                          <Button
                            size="sm"
                            variant="secondary"
                            onClick={() => handleStatusChange(user)}
                            disabled={isBusy}
                          >
                            {isSuspended ? "Reactivate" : "Suspend"}
                          </Button>
                        )}

                        {!isBanned && (
                          <Button
                            size="sm"
                            variant="danger"
                            onClick={() => handleBan(user)}
                            disabled={isBusy}
                          >
                            Ban
                          </Button>
                        )}

                        <Button
                          size="sm"
                          variant="danger"
                          onClick={() => handleDelete(user)}
                          disabled={isBusy}
                        >
                          Delete
                        </Button>

                        {user.emailConfirmed &&
                          user.accountStatus === "Active" && (
                            <Button
                              size="sm"
                              variant="secondary"
                              onClick={() => handlePasswordReset(user)}
                              disabled={isBusy}
                            >
                              Send password reset
                            </Button>
                          )}

                        {user.twoFactorEnabled &&
                          user.accountStatus === "Active" && (
                            <Button
                              size="sm"
                              variant="secondary"
                              onClick={() => handleTwoFactorReset(user)}
                              disabled={isBusy}
                            >
                              Reset 2FA
                            </Button>
                          )}

                        {isBusy && (
                          <span className="inline-flex items-center gap-2 text-xs text-ink-500">
                            <Spinner />
                            Processing...
                          </span>
                        )}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </Card>
    )}

    <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-ink-500">
      <span>
        {isLoading
          ? "Updating user list..."
          : `${users.length} user${users.length === 1 ? "" : "s"} found`}
      </span>
    </div>
  </div>
);}
