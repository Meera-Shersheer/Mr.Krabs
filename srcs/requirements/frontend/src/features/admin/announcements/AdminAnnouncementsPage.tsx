import { useCallback, useEffect, useState } from "react";
import type { FormEvent } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
import { adminUsersService } from "../users/adminUsersService";
import { adminBroadcastsService } from "./adminBroadcastsService";
import type {
  AdminBroadcastRequest,
  AdminBroadcastResult,
  BroadcastAudience,
  BroadcastType,
} from "./types";
import type { AdminUser } from "../users/types";

const AUDIENCES: { value: BroadcastAudience; label: string }[] = [
  { value: "ALL", label: "All active users" },
  { value: "SELECTED", label: "Selected users" },
  { value: "WORKSPACEOWNERS", label: "Organization workspace owners" },
  { value: "INACTIVE", label: "Inactive users" },
];

const BROADCAST_TYPES: BroadcastType[] = [
  "Info",
  "Warning",
  "Maintenance",
];

export function AdminAnnouncementsPage() {
  const [audience, setAudience] = useState<BroadcastAudience>("ALL");
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [selectedUserIds, setSelectedUserIds] = useState<string[]>([]);

  const [title, setTitle] = useState("");
  const [message, setMessage] = useState("");
  const [type, setType] = useState<BroadcastType>("Info");
  const [actionUrl, setActionUrl] = useState("");
  const [sendEmail, setSendEmail] = useState(false);

  const [isLoadingUsers, setIsLoadingUsers] = useState(false);
  const [isSending, setIsSending] = useState(false);

  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [result, setResult] = useState<AdminBroadcastResult | null>(null);

  const loadUsers = useCallback(() => {
    return adminUsersService
      .getUsers()
      .then((response) => {
        setUsers(
          response.filter((user) => user.accountStatus === "Active"),
        );
        setError(null);
      })
      .catch((err: unknown) => {
        setError(getFriendlyErrorMessage(err));
      })
      .finally(() => {
        setIsLoadingUsers(false);
      });
  }, []);

  useEffect(() => {
    if (audience === "SELECTED") {
      void loadUsers();
    }
  }, [audience, loadUsers]);

  const handleAudienceChange = (nextAudience: BroadcastAudience) => {
    setAudience(nextAudience);
    setSelectedUserIds([]);
    setResult(null);
    setSuccess(null);
    setError(null);

    if (nextAudience === "SELECTED") {
      setIsLoadingUsers(true);
    }
  };

  const handleUserSelection = (userId: string, checked: boolean) => {
    setSelectedUserIds((current) =>
      checked
        ? [...current, userId]
        : current.filter((id) => id !== userId),
    );
  };

  const handleSelectAllUsers = (checked: boolean) => {
    setSelectedUserIds(
      checked ? users.map((user) => user.userId) : [],
    );
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    if (audience === "SELECTED" && selectedUserIds.length === 0) {
      setError("Select at least one active user.");
      return;
    }

    const trimmedTitle = title.trim();
    const trimmedMessage = message.trim();
    const trimmedUrl = actionUrl.trim();

    if (!trimmedTitle || !trimmedMessage) {
      setError("Title and message are required.");
      return;
    }

    if (trimmedUrl) {
      try {
        const parsedUrl = new URL(trimmedUrl);

        if (
          parsedUrl.protocol !== "http:" &&
          parsedUrl.protocol !== "https:"
        ) {
          setError("Action URL must use HTTP or HTTPS.");
          return;
        }
      } catch {
        setError("Enter a valid absolute action URL.");
        return;
      }
    }

    const confirmed = window.confirm(
      `Send this announcement to ${
        audience === "SELECTED"
          ? `${selectedUserIds.length} selected user(s)`
          : AUDIENCES.find((item) => item.value === audience)?.label
      }?`,
    );

    if (!confirmed) return;

    const request: AdminBroadcastRequest = {
      audience,
      userIds: audience === "SELECTED" ? selectedUserIds : [],
      title: trimmedTitle,
      message: trimmedMessage,
      type,
      sendEmail,
      actionUrl: trimmedUrl || null,
    };

    setIsSending(true);
    setError(null);
    setSuccess(null);
    setResult(null);

    try {
      const response = await adminBroadcastsService.send(request);

      setResult(response);
      setSuccess("Announcement sent successfully.");
      setSelectedUserIds([]);
      setTitle("");
      setMessage("");
      setActionUrl("");
      setSendEmail(false);
    } catch (err) {
      setError(getFriendlyErrorMessage(err));
    } finally {
      setIsSending(false);
    }
  };

  const allUsersSelected =
    users.length > 0 && selectedUserIds.length === users.length;

  return (
    <section>
      <header>
        <h2>Announcements</h2>
        <p>
          Send platform announcements to active users, specific users,
          organization workspace owners, or inactive users.
        </p>
      </header>

      {error && <p role="alert">{error}</p>}
      {success && <p role="status">{success}</p>}

      <form onSubmit={(event) => void handleSubmit(event)}>
        <section aria-label="Announcement audience">
          <h3>Audience</h3>

          <label htmlFor="broadcast-audience">Send to</label>
          <select
            id="broadcast-audience"
            value={audience}
            onChange={(event) =>
              handleAudienceChange(
                event.target.value as BroadcastAudience,
              )
            }
            disabled={isSending}
          >
            {AUDIENCES.map((item) => (
              <option key={item.value} value={item.value}>
                {item.label}
              </option>
            ))}
          </select>

          {audience === "SELECTED" && (
            <div>
              <h4>Select active users</h4>

              {isLoadingUsers ? (
                <p>Loading users...</p>
              ) : users.length === 0 ? (
                <p>No active users available.</p>
              ) : (
                <>
                  <label>
                    <input
                      type="checkbox"
                      checked={allUsersSelected}
                      onChange={(event) =>
                        handleSelectAllUsers(event.target.checked)
                      }
                      disabled={isSending}
                    />
                    Select all active users ({users.length})
                  </label>

                  <div style={{ maxHeight: "300px", overflowY: "auto" }}>
                    {users.map((user) => (
                      <label
                        key={user.userId}
                        style={{ display: "block" }}
                      >
                        <input
                          type="checkbox"
                          checked={selectedUserIds.includes(user.userId)}
                          onChange={(event) =>
                            handleUserSelection(
                              user.userId,
                              event.target.checked,
                            )
                          }
                          disabled={isSending}
                        />
                        {user.name} ({user.email ?? "No email"})
                      </label>
                    ))}
                  </div>

                  <p>
                    {selectedUserIds.length} user(s) selected.
                  </p>
                </>
              )}
            </div>
          )}
        </section>

        <section aria-label="Announcement content">
          <h3>Announcement content</h3>

          <div>
            <label htmlFor="broadcast-title">Title</label>
            <input
              id="broadcast-title"
              type="text"
              maxLength={100}
              required
              value={title}
              onChange={(event) => setTitle(event.target.value)}
              disabled={isSending}
            />
            <small>{title.length}/100</small>
          </div>

          <div>
            <label htmlFor="broadcast-message">Message</label>
            <textarea
              id="broadcast-message"
              required
              maxLength={1000}
              rows={5}
              value={message}
              onChange={(event) => setMessage(event.target.value)}
              disabled={isSending}
            />
            <small>{message.length}/1000</small>
          </div>

          <div>
            <label htmlFor="broadcast-type">Announcement type</label>
            <select
              id="broadcast-type"
              value={type}
              onChange={(event) =>
                setType(event.target.value as BroadcastType)
              }
              disabled={isSending}
            >
              {BROADCAST_TYPES.map((item) => (
                <option key={item} value={item}>
                  {item}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label htmlFor="broadcast-action-url">
              Action URL (optional)
            </label>
            <input
              id="broadcast-action-url"
              type="url"
              maxLength={2048}
              placeholder="https://example.com"
              value={actionUrl}
              onChange={(event) => setActionUrl(event.target.value)}
              disabled={isSending}
            />
          </div>
        </section>

        <section aria-label="Email delivery">
          <h3>Email delivery</h3>

          <label>
            <input
              type="checkbox"
              checked={sendEmail}
              onChange={(event) => setSendEmail(event.target.checked)}
              disabled={isSending}
            />
            Also send this announcement by email
          </label>

          <p>
            Emails are sent only to users with confirmed email addresses.
            Users without confirmed addresses will be skipped.
          </p>
        </section>

        <button
          type="submit"
          disabled={
            isSending ||
            (audience === "SELECTED" &&
              (isLoadingUsers || selectedUserIds.length === 0))
          }
        >
          {isSending ? "Sending..." : "Send announcement"}
        </button>
      </form>

      {result && (
        <section aria-label="Announcement delivery results">
          <h3>Delivery report</h3>

          <dl>
            <dt>Notification recipients</dt>
            <dd>{result.recipientCount}</dd>

            {sendEmail || result.emailsSent + result.emailsFailed +
              result.emailsSkipped > 0 ? (
              <>
                <dt>Emails sent</dt>
                <dd>{result.emailsSent}</dd>

                <dt>Emails failed</dt>
                <dd>{result.emailsFailed}</dd>

                <dt>Emails skipped</dt>
                <dd>{result.emailsSkipped}</dd>
              </>
            ) : null}
          </dl>
        </section>
      )}
    </section>
  );
}