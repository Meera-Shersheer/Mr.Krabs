import { useCallback, useEffect, useState } from "react";
import type { FormEvent } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
import {
  Alert,
  Badge,
  Button,
  Card,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Select,
  Spinner,
  Textarea,
} from "../../../components/ui/Primitives";
import { adminUsersService } from "../users/adminUsersService";
import type { AdminUser } from "../users/types";
import { adminBroadcastsService } from "./adminBroadcastsService";
import type {
  AdminBroadcastRequest,
  AdminBroadcastResult,
  BroadcastAudience,
  BroadcastType,
} from "./types";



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
    <section className="space-y-6">
      <PageHeader
        title="Announcements"
       // description="Send platform announcements to active users, selected users, organization owners, or inactive users."
      />

      {error && <Alert tone="error">{error}</Alert>}
      {success && <Alert tone="success">{success}</Alert>}

      <form onSubmit={(event) => void handleSubmit(event)} className="space-y-6">
        <Card padding="lg" className="space-y-5">
          <div>
            <h3 className="text-lg font-semibold text-ink-900">Audience</h3>
            <p className="mt-1 text-sm text-ink-500">
              Choose who should receive this announcement.
            </p>
          </div>

          <Field label="Send to" htmlFor="broadcast-audience" required>
            <Select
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
            </Select>
          </Field>

          {audience === "SELECTED" && (
            <div className="space-y-4 rounded-xl border border-ink-100 bg-sand-50 p-4">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <h4 className="font-semibold text-ink-900">
                    Select active users
                  </h4>
                  <p className="mt-1 text-sm text-ink-500">
                    Choose the individual users who should receive this
                    announcement.
                  </p>
                </div>
                <Badge tone="info">
                  {selectedUserIds.length} selected
                </Badge>
              </div>

              {isLoadingUsers ? (
                <div className="flex justify-center py-6">
                  <Spinner />
                </div>
              ) : users.length === 0 ? (
                <EmptyState
                  title="No active users available"
                  description="There are currently no active users to select."
                />
              ) : (
                <>
                  <label className="flex cursor-pointer items-center gap-3 rounded-lg border border-ink-100 bg-white p-3">
                    <input
                      type="checkbox"
                      checked={allUsersSelected}
                      onChange={(event) =>
                        handleSelectAllUsers(event.target.checked)
                      }
                      disabled={isSending}
                    />
                    <span className="font-semibold text-ink-800">
                      Select all active users ({users.length})
                    </span>
                  </label>

                  <div className="max-h-72 space-y-1 overflow-y-auto rounded-lg border border-ink-100 bg-white p-2">
                    {users.map((user) => (
                      <label
                        key={user.userId}
                        className="flex cursor-pointer items-center gap-3 rounded-lg px-3 py-2.5 transition-colors hover:bg-sand-50"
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
                        <span className="min-w-0">
                          <span className="block truncate font-medium text-ink-900">
                            {user.name}
                          </span>
                          <span className="block truncate text-xs text-ink-500">
                            {user.email ?? "No email"}
                          </span>
                        </span>
                      </label>
                    ))}
                  </div>
                </>
              )}
            </div>
          )}
        </Card>

        <Card padding="lg" className="space-y-5">
          <div>
            <h3 className="text-lg font-semibold text-ink-900">
              Announcement content
            </h3>
            <p className="mt-1 text-sm text-ink-500">
              Write the message that recipients will see.
            </p>
          </div>

          <Field
            label="Title"
            htmlFor="broadcast-title"
            required
            hint={`${title.length}/100 characters`}
          >
            <Input
              id="broadcast-title"
              type="text"
              maxLength={100}
              required
              value={title}
              onChange={(event) => setTitle(event.target.value)}
              disabled={isSending}
              placeholder="Enter an announcement title"
            />
          </Field>

          <Field
            label="Message"
            htmlFor="broadcast-message"
            required
            hint={`${message.length}/1000 characters`}
          >
            <Textarea
              id="broadcast-message"
              required
              maxLength={1000}
              rows={5}
              value={message}
              onChange={(event) => setMessage(event.target.value)}
              disabled={isSending}
              placeholder="Write your announcement..."
            />
          </Field>

          <Field
            label="Announcement type"
            htmlFor="broadcast-type"
            required
          >
            <Select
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
            </Select>
          </Field>

          <div className="flex flex-wrap items-center gap-2">
            <span className="text-sm font-semibold text-ink-600">
              Preview type:
            </span>
            <Badge
              tone={
                type === "Warning"
                  ? "warning"
                  : type === "Maintenance"
                    ? "danger"
                    : "info"
              }
            >
              {type}
            </Badge>
          </div>

          <Field
            label="Action URL (optional)"
            htmlFor="broadcast-action-url"
            hint="Recipients can use this link to open the related page."
          >
            <Input
              id="broadcast-action-url"
              type="url"
              maxLength={2048}
              placeholder="https://example.com"
              value={actionUrl}
              onChange={(event) => setActionUrl(event.target.value)}
              disabled={isSending}
            />
          </Field>
        </Card>

        <Card padding="lg" className="space-y-4">
          <div>
            <h3 className="text-lg font-semibold text-ink-900">
              Email delivery
            </h3>
            <p className="mt-1 text-sm text-ink-500">
              Choose whether to send the announcement through email as well
              as in-app notifications.
            </p>
          </div>

          <label className="flex cursor-pointer items-start gap-3 rounded-xl border border-ink-100 bg-sand-50 p-4">
            <input
              type="checkbox"
              className="mt-1"
              checked={sendEmail}
              onChange={(event) => setSendEmail(event.target.checked)}
              disabled={isSending}
            />
            <span>
              <span className="block font-semibold text-ink-900">
                Also send this announcement by email
              </span>
              <span className="mt-1 block text-sm text-ink-500">
                Emails are sent only to users with confirmed email addresses.
                Users without confirmed addresses will be skipped.
              </span>
            </span>
          </label>
        </Card>

        <div className="flex flex-wrap items-center justify-end gap-3">
          {audience === "SELECTED" && (
            <span className="mr-auto text-sm text-ink-500">
              {selectedUserIds.length} recipient(s) selected
            </span>
          )}

          <Button
            type="submit"
            disabled={
              isSending ||
              (audience === "SELECTED" &&
                (isLoadingUsers || selectedUserIds.length === 0))
            }
            isLoading={isSending}
          >
            Send announcement
          </Button>
        </div>
      </form>

      {result && (
        <Card padding="lg" className="space-y-5">
          <div>
            <h3 className="text-lg font-semibold text-ink-900">
              Delivery report
            </h3>
            <p className="mt-1 text-sm text-ink-500">
              Results returned by the announcement service.
            </p>
          </div>

          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <div className="rounded-xl border border-ink-100 bg-sand-50 p-4">
              <p className="text-xs font-semibold uppercase tracking-wide text-ink-500">
                Notification recipients
              </p>
              <p className="mt-2 text-2xl font-bold tabular-nums text-ink-900">
                {result.recipientCount}
              </p>
            </div>

            <div className="rounded-xl border border-money-200 bg-money-50 p-4">
              <p className="text-xs font-semibold uppercase tracking-wide text-money-700">
                Emails sent
              </p>
              <p className="mt-2 text-2xl font-bold tabular-nums text-money-700">
                {result.emailsSent}
              </p>
            </div>

            <div className="rounded-xl border border-danger-200 bg-danger-50 p-4">
              <p className="text-xs font-semibold uppercase tracking-wide text-danger-700">
                Emails failed
              </p>
              <p className="mt-2 text-2xl font-bold tabular-nums text-danger-700">
                {result.emailsFailed}
              </p>
            </div>

            <div className="rounded-xl border border-warning-200 bg-warning-50 p-4">
              <p className="text-xs font-semibold uppercase tracking-wide text-warning-700">
                Emails skipped
              </p>
              <p className="mt-2 text-2xl font-bold tabular-nums text-warning-700">
                {result.emailsSkipped}
              </p>
            </div>
          </div>
        </Card>
      )}
    </section>
  );
}