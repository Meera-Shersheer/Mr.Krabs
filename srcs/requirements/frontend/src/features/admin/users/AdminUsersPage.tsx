
import { useCallback, useEffect, useState } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
import { adminUsersService } from "./adminUsersService";
import type { AdminUser } from "./types";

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

  const loadUsers = useCallback(async () => {
    setIsLoading(true);
    setError(null);

    try {
      const result = await adminUsersService.getUsers(search, role);
      setUsers(result);
    } catch (err) {
      setError(getFriendlyErrorMessage(err));
    } finally {
      setIsLoading(false);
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

  const handleRoleChange = (user: AdminUser) => {
    const nextRole = user.role === "Admin" ? "User" : "Admin";

    if (
      !window.confirm(
        `Change ${user.name}'s role from ${user.role} to ${nextRole}?`,
      )
    ) {
      return;
    }

    void runUserAction(user.userId, async () => {
      await adminUsersService.updateRole(user.userId, {
        role: nextRole,
      });
    });
  };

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
    <section>
      <header>
        <h2>User management</h2>
        <p>View and manage registered platform accounts.</p>

        <button type="button" onClick={openCreateForm}>
          Create user
        </button>

        <button
          type="button"
          onClick={() => void loadUsers()}
          disabled={isLoading}
        >
          {isLoading ? "Loading..." : "Refresh"}
        </button>

        <button
          type="button"
          onClick={() => void handleExport()}
          disabled={isExporting}
        >
          {isExporting ? "Exporting..." : "Export CSV"}
        </button>
      </header>

      {formOpen && (
        <section aria-labelledby="user-form-title">
          <h3 id="user-form-title">
            {editingUser ? "Edit user" : "Create user"}
          </h3>

          <form onSubmit={(event) => void handleSaveUser(event)}>
            <div>
              <label htmlFor="user-full-name">Full name</label>
              <input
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
              />
            </div>

            <div>
              <label htmlFor="user-email">Email</label>
              <input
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
              />
            </div>

            {!editingUser && (
              <>
                <div>
                  <label htmlFor="user-password">Initial password</label>
                  <input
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
                  />
                </div>

                <div>
                  <label htmlFor="new-user-role">Role</label>
                  <select
                    id="new-user-role"
                    value={draft.role}
                    onChange={(event) =>
                      setDraft((current) => ({
                        ...current,
                        role: event.target.value as "Admin" | "User",
                      }))
                    }
                  >
                    <option value="User">User</option>
                    <option value="Admin">Admin</option>
                  </select>
                </div>
              </>
            )}

            {editingUser && (
              <p>
                Changing the email address will require the user to confirm
                the new address again.
              </p>
            )}

            {formError && <p role="alert">{formError}</p>}

            <button type="submit" disabled={isSaving}>
              {isSaving ? "Saving..." : "Save user"}
            </button>

            <button
              type="button"
              onClick={closeForm}
              disabled={isSaving}
            >
              Cancel
            </button>
          </form>
        </section>
      )}

      <section aria-label="User filters">
        <label htmlFor="user-search">Search users</label>
        <input
          id="user-search"
          type="search"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          placeholder="Search by name, email, or user ID"
        />

        <label htmlFor="user-role-filter">Role</label>
        <select
          id="user-role-filter"
          value={role}
          onChange={(event) => setRole(event.target.value as RoleFilter)}
        >
          <option value="">All roles</option>
          <option value="Admin">Admins</option>
          <option value="User">Users</option>
        </select>
      </section>

      {error && (
        <p role="alert">
          {error}
          <button type="button" onClick={() => void loadUsers()}>
            Retry
          </button>
        </p>
      )}

      {actionError && <p role="alert">{actionError}</p>}
      {exportError && <p role="alert">{exportError}</p>}

      {!error && !isLoading && users.length === 0 && (
        <p>No users match the current filters.</p>
      )}

      {users.length > 0 && (
        <div style={{ overflowX: "auto" }}>
          <table>
            <thead>
              <tr>
                <th scope="col">User</th>
                <th scope="col">Role</th>
                <th scope="col">Status</th>
                <th scope="col">Email verified</th>
                <th scope="col">2FA</th>
                <th scope="col">Workspaces</th>
                <th scope="col">Shared goals</th>
                <th scope="col">Last active</th>
                <th scope="col">Registered</th>
                <th scope="col">Actions</th>
              </tr>
            </thead>

            <tbody>
              {users.map((user) => {
                const isBusy = busyUserId === user.userId;
                const isBanned = user.accountStatus === "Banned";
                const isSuspended = user.accountStatus === "Suspended";

                return (
                  <tr key={user.userId}>
                    <td>
                      <strong>{user.name}</strong>
                      <br />
                      <span>{user.email ?? "No email"}</span>
                      <br />
                      <small>{user.userId}</small>
                    </td>

                    <td>{user.role}</td>
                    <td>{user.accountStatus}</td>
                    <td>{user.emailConfirmed ? "Yes" : "No"}</td>
                    <td>
                      {user.twoFactorEnabled ? "Enabled" : "Disabled"}
                    </td>
                    <td>{user.workspaceCount}</td>
                    <td>{user.sharedGoalCount}</td>
                    <td>{formatDate(user.lastActiveAt)}</td>
                    <td>{formatDate(user.createdAt)}</td>

                    <td>
                      <div>
                        <button
                          type="button"
                          onClick={() => openEditForm(user)}
                          disabled={isBusy}
                        >
                          Edit
                        </button>

                        <button
                          type="button"
                          onClick={() => handleRoleChange(user)}
                          disabled={isBusy || isBanned}
                        >
                          {user.role === "Admin"
                            ? "Demote"
                            : "Promote"}
                        </button>

                        {!isBanned && (
                          <button
                            type="button"
                            onClick={() => handleStatusChange(user)}
                            disabled={isBusy}
                          >
                            {isSuspended ? "Reactivate" : "Suspend"}
                          </button>
                        )}

                        {!isBanned && (
                          <button
                            type="button"
                            onClick={() => handleBan(user)}
                            disabled={isBusy}
                          >
                            Ban
                          </button>
                        )}

                        {user.emailConfirmed &&
                          user.accountStatus === "Active" && (
                            <button
                              type="button"
                              onClick={() => handlePasswordReset(user)}
                              disabled={isBusy}
                            >
                              Send password reset
                            </button>
                          )}

                        {user.twoFactorEnabled &&
                          user.accountStatus === "Active" && (
                            <button
                              type="button"
                              onClick={() => handleTwoFactorReset(user)}
                              disabled={isBusy}
                            >
                              Reset 2FA
                            </button>
                          )}

                        {isBusy && <span> Processing...</span>}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {!error && (
        <p>
          {isLoading
            ? "Updating user list..."
            : `${users.length} user${users.length === 1 ? "" : "s"} found`}
        </p>
      )}
    </section>
  );
}
