/**
 * Every event the backend sends through the FinancialTrackerHub.
 *
 * They are payload-less signals: the only contract is the event name. On
 * receipt the frontend re-fetches the affected resource instead of patching
 * local state, which also refreshes RowVersions and avoids stale-write 409s.
 */

/** Sent to `Clients.Group("workspace_{id}")` — only after JoinWorkspaceGroup. */
export const WORKSPACE_EVENTS = [
	"CategoryCreated",
	"CategoryUpdated",
	"CategoryDeleted",
	"TransactionCreated",
	"TransactionUpdated",
	"TransactionDeleted",
	"BudgetCreated",
	"BudgetUpdated",
	"BudgetDeleted",
	"SavingGoalCreated",
	"SavingGoalUpdated",
	"SavingGoalDeleted",
	"SavingGoalContributionAdded",
	"SavingGoalContributionDeleted",
	"WorkspaceUpdated",
	"WorkspaceDeleted",
	"WorkspaceOwnershipUpdated",
	"WorkspaceMemberDeleted",
	"WorkspaceMemberLeft",
] as const;

/** Sent to `Clients.User(id)` — every connection of that user, no group needed. */
export const USER_EVENTS = [
	"WorkspaceCreated",
	"InvitationCreated",
	"InvitationAccepted",
	"InvitationDeclined",
	"InvitationCancelled",
	"NotificationsUpdated",
	"ExportRequestsChanged",
	"ComplianceQueueChanged",
	"AdminDashboardChanged",
] as const;

export type HubEvent =
	| (typeof WORKSPACE_EVENTS)[number]
	| (typeof USER_EVENTS)[number];

export const ALL_HUB_EVENTS = [
	...WORKSPACE_EVENTS,
	...USER_EVENTS,
] as const satisfies readonly HubEvent[];

export const ADMIN_DASHBOARD_EVENTS = [
	"AdminDashboardChanged",
] as const satisfies readonly HubEvent[];

export const TRANSACTION_EVENTS = [
	"TransactionCreated",
	"TransactionUpdated",
	"TransactionDeleted",
] as const satisfies readonly HubEvent[];

export const CATEGORY_EVENTS = [
	"CategoryCreated",
	"CategoryUpdated",
	"CategoryDeleted",
] as const satisfies readonly HubEvent[];

export const BUDGET_EVENTS = [
	"BudgetCreated",
	"BudgetUpdated",
	"BudgetDeleted",
] as const satisfies readonly HubEvent[];

export const SAVING_GOAL_EVENTS = [
	"SavingGoalCreated",
	"SavingGoalUpdated",
	"SavingGoalDeleted",
] as const satisfies readonly HubEvent[];

export const SAVING_GOAL_CONTRIBUTION_EVENTS = [
	"SavingGoalContributionAdded",
	"SavingGoalContributionDeleted",
] as const satisfies readonly HubEvent[];

/** Everything that can change a dashboard report. */
export const DASHBOARD_EVENTS = [
	...TRANSACTION_EVENTS,
	...CATEGORY_EVENTS,
	...BUDGET_EVENTS,
	...SAVING_GOAL_EVENTS,
	...SAVING_GOAL_CONTRIBUTION_EVENTS,
] as const satisfies readonly HubEvent[];

export const INVITATION_EVENTS = [
	"InvitationCreated",
	"InvitationAccepted",
	"InvitationDeclined",
	"InvitationCancelled",
] as const satisfies readonly HubEvent[];

export const WORKSPACE_MEMBER_EVENTS = [
	"WorkspaceOwnershipUpdated",
	"WorkspaceMemberDeleted",
	"WorkspaceMemberLeft",
] as const satisfies readonly HubEvent[];

/** Events that can change the set of workspaces the user can see. */
export const WORKSPACE_LIST_EVENTS = [
	"WorkspaceCreated",
	"WorkspaceUpdated",
	"WorkspaceDeleted",
	...WORKSPACE_MEMBER_EVENTS,
] as const satisfies readonly HubEvent[];

/** The bell and notifications page care about this one only. */
export const NOTIFICATION_EVENTS = [
	"NotificationsUpdated",
] as const satisfies readonly HubEvent[];
