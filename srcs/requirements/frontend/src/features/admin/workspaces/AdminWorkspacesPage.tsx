
import { useCallback, useEffect, useRef, useState } from "react";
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
  StatCard,
} from "../../../components/ui/Primitives";
import { adminWorkspacesService } from "./adminWorkspacesService";
import type {
  AdminWorkspace,
  AdminWorkspaceDetails,
  WorkspaceOwnershipSettings,
  WorkspaceType,
} from "./types";


type WorkspaceFilter = "All" | WorkspaceType;

export function AdminWorkspacesPage() {
  const [workspaces, setWorkspaces] = useState<AdminWorkspace[]>([]);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const detailsRequestSequence = useRef(0);
  const selectedIdRef = useRef<number | null>(null);
  const [details, setDetails] = useState<AdminWorkspaceDetails | null>(null);
  const [settings, setSettings] =
    useState<WorkspaceOwnershipSettings | null>(null);

  const [filter, setFilter] = useState<WorkspaceFilter>("All");
  const [search, setSearch] = useState("");

  const [isLoading, setIsLoading] = useState(true);
  const [isSettingsLoading, setIsSettingsLoading] = useState(true);
  const [isSavingSettings, setIsSavingSettings] = useState(false);
  const [isTransferring, setIsTransferring] = useState(false);

  const [newOwnerId, setNewOwnerId] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [settingsError, setSettingsError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const workspacesRequestSequence = useRef(0);
  const settingsRequestSequence = useRef(0);


const loadWorkspaces = useCallback(async () => {
  const requestId = ++workspacesRequestSequence.current;

  try {
    const result = await adminWorkspacesService.getWorkspaces();

    if (requestId !== workspacesRequestSequence.current) return;

    setError(null);
    setWorkspaces(result);
  } catch (err) {
    if (requestId === workspacesRequestSequence.current) {
      setError(getFriendlyErrorMessage(err));
    }
  } finally {
    if (requestId === workspacesRequestSequence.current) {
      setIsLoading(false);
    }
  }
}, []);

const loadSettings = useCallback(async () => {
  const requestId = ++settingsRequestSequence.current;

  try {
    const result = await adminWorkspacesService.getOwnershipSettings();

    if (requestId !== settingsRequestSequence.current) return;

    setSettingsError(null);
    setSettings(result);
  } catch (err) {
    if (requestId === settingsRequestSequence.current) {
      setSettingsError(getFriendlyErrorMessage(err));
    }
  } finally {
    if (requestId === settingsRequestSequence.current) {
      setIsSettingsLoading(false);
    }
  }
}, []);

useEffect(() => {
  const initialLoad = window.setTimeout(() => {
    void loadWorkspaces();
    void loadSettings();
  }, 0);

  return () => window.clearTimeout(initialLoad);
}, [loadSettings, loadWorkspaces]);

const loadDetails = useCallback(async (id: number) => {
  if (selectedIdRef.current !== id) return;

  const requestId = ++detailsRequestSequence.current;

  try {
    const result = await adminWorkspacesService.getWorkspace(id);

    if (
      requestId !== detailsRequestSequence.current ||
      selectedIdRef.current !== id
    ) {
      return;
    }

    setError(null);
    setDetails(result);
  } catch (err) {
    if (
      requestId === detailsRequestSequence.current &&
      selectedIdRef.current === id
    ) {
      setError(getFriendlyErrorMessage(err));
    }
  }
}, []);


  const filteredWorkspaces = workspaces.filter((workspace) => {
    const matchesType =
      filter === "All" || workspace.type === filter;

    const query = search.trim().toLowerCase();
    const matchesSearch =
      !query ||
      workspace.name.toLowerCase().includes(query) ||
      workspace.owner?.name.toLowerCase().includes(query) ||
      String(workspace.id).includes(query);

    return matchesType && matchesSearch;
  });

  const handleSaveSettings = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    if (!settings) return;

    setIsSavingSettings(true);
    setSettingsError(null);
    setMessage(null);

    try {
      const updated = await adminWorkspacesService.updateOwnershipSettings({
        enabled: settings.enabled,
        inactivityDays: settings.inactivityDays,
        rowVersion: settings.rowVersion,
      });

      setSettings(updated);
      setMessage("Ownership settings updated.");
    } catch (err) {
      setSettingsError(getFriendlyErrorMessage(err));
    } finally {
      setIsSavingSettings(false);
    }
  };

  const handleTransferOwnership = async () => {
    if (!details || !newOwnerId) return;

    const selectedMember = details.members.find(
      (member) => member.userId === newOwnerId,
    );

    if (!selectedMember) return;

    const confirmed = window.confirm(
      `Transfer ownership of "${details.workspace.name}" to ${selectedMember.name}?`,
    );

    if (!confirmed) return;

    setIsTransferring(true);
    setError(null);
    setMessage(null);

    try {
      await adminWorkspacesService.transferOwnership(
        details.workspace.id,
        { newOwnerUserId: newOwnerId },
      );

      setMessage("Workspace ownership transferred.");
      setNewOwnerId("");

    if (selectedIdRef.current === details.workspace.id) {
      await loadDetails(details.workspace.id);
    }

    await loadWorkspaces();
    } catch (err) {
      setError(getFriendlyErrorMessage(err));
    } finally {
      setIsTransferring(false);
    }
  };

const selectedWorkspace =
  details?.workspace.id === selectedId ? details : null;

	const handleRefresh = () => {
	  setIsLoading(true);
	  setIsSettingsLoading(true);
	  setError(null);
	  setSettingsError(null);

	  void loadWorkspaces();
	  void loadSettings();

	  if (selectedId !== null) {
	    void loadDetails(selectedId);
	  }
	};


 return (
<section className="space-y-6">
<PageHeader
title="Workspace management"
//description="Review platform workspaces, membership, and ownership."
actions={
<Button
type="button"
variant="secondary"
onClick={handleRefresh}
isLoading={isLoading || isSettingsLoading}
>
Refresh
</Button>
}
/>

{error && <Alert tone="error">{error}</Alert>}
{message && <Alert tone="success">{message}</Alert>}

<Card padding="lg" className="space-y-5">
<div className="flex flex-wrap items-center justify-between gap-3">
<div>
<h3 className="text-lg font-semibold text-ink-900">
Workspaces
</h3>
<p className="text-sm text-ink-500">
{workspaces.length} total workspaces
</p>
</div>
</div>

<div className="grid gap-4 sm:grid-cols-2">
<Field label="Search" htmlFor="workspace-search">
<Input
id="workspace-search"
type="search"
value={search}
onChange={(event) => setSearch(event.target.value)}
placeholder="Search by workspace, owner, or ID"
/>
</Field>

<Field label="Workspace type" htmlFor="workspace-filter">
<Select
id="workspace-filter"
value={filter}
onChange={(event) =>
setFilter(event.target.value as WorkspaceFilter)
}
>
<option value="All">All types</option>
<option value="Personal">Personal</option>
<option value="Organization">Organization</option>
</Select>
</Field>
</div>

{isLoading ? (
<div className="flex justify-center py-10">
<Spinner />
</div>
) : filteredWorkspaces.length === 0 ? (
<EmptyState
            title="No workspaces found"
            description="No workspaces match your current search or filter."
          />
) : (
<div className="overflow-x-auto">
<table className="w-full min-w-[850px] text-left text-sm">
<thead>
<tr className="border-b border-sand-200 text-xs uppercase tracking-wide text-ink-500">
<th className="px-3 py-3">Workspace</th>
<th className="px-3 py-3">Type</th>
<th className="px-3 py-3">Owner</th>
<th className="px-3 py-3">Members</th>
<th className="px-3 py-3">Active shared goals</th>
<th className="px-3 py-3">Created</th>
<th className="px-3 py-3">Details</th>
</tr>
</thead>
<tbody className="divide-y divide-sand-200">
{filteredWorkspaces.map((workspace) => (
<tr
                    key={workspace.id}
                    className="transition-colors hover:bg-sand-50"
                  >
<td className="px-3 py-3 font-medium text-ink-900">
{workspace.name}
</td>
<td className="px-3 py-3">
<Badge
tone={
workspace.type === "Organization"
? "info"
: "neutral"
}
>
{workspace.type}
</Badge>
</td>
<td className="px-3 py-3 text-ink-600">
{workspace.owner?.name ?? "No owner"}
</td>
<td className="px-3 py-3 tabular-nums">
{workspace.memberCount}
</td>
<td className="px-3 py-3 tabular-nums">
{workspace.activeSharedGoals}
</td>
<td className="px-3 py-3 text-ink-600">
{new Date(workspace.createdAt).toLocaleDateString()}
</td>
<td className="px-3 py-3">
<Button
type="button"
size="sm"
variant={
selectedId === workspace.id
? "primary"
: "secondary"
}
onClick={() => {
  selectedIdRef.current = workspace.id;
  detailsRequestSequence.current += 1;

  setDetails(null);
  setSelectedId(workspace.id);

  void loadDetails(workspace.id);
}}

aria-pressed={selectedId === workspace.id}
>
{selectedId === workspace.id ? "Selected" : "View"}
</Button>
</td>
</tr>
))}
</tbody>
</table>
</div>
)}
</Card>

<Card padding="lg" className="space-y-5">
<div>
<h3 className="text-lg font-semibold text-ink-900">
Workspace details
</h3>
<p className="text-sm text-ink-500">
Inspect workspace information and its current members.
</p>
</div>

{!selectedWorkspace ? (
<EmptyState
title={
selectedId === null
? "No workspace selected"
: "Loading workspace details"
}
description={
selectedId === null
? "Select a workspace from the list above to view its details."
: "Please wait while the workspace information loads."
}
/>
) : (
<>
<div className="flex flex-wrap items-center justify-between gap-3">
<h4 className="text-base font-semibold text-ink-900">
{selectedWorkspace.workspace.name}
</h4>
<Badge
tone={
selectedWorkspace.workspace.type === "Organization"
? "info"
: "neutral"
}
>
{selectedWorkspace.workspace.type}
</Badge>
</div>

<div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
<StatCard
                label="Workspace ID"
                value={selectedWorkspace.workspace.id}
              />
<StatCard
                label="Type"
                value={selectedWorkspace.workspace.type}
              />
<StatCard
label="Owner"
value={selectedWorkspace.workspace.owner?.name ?? "No owner"}
/>
<StatCard
                label="Members"
                value={selectedWorkspace.members.length}
              />
</div>

<div className="space-y-3">
<h4 className="font-semibold text-ink-900">Members</h4>

{selectedWorkspace.members.length === 0 ? (
<EmptyState
                  title="No members"
                  description="This workspace currently has no members."
                />
) : (
<div className="overflow-x-auto">
<table className="w-full min-w-[650px] text-left text-sm">
<thead>
<tr className="border-b border-sand-200 text-xs uppercase tracking-wide text-ink-500">
<th className="px-3 py-3">Name</th>
<th className="px-3 py-3">User ID</th>
<th className="px-3 py-3">Role</th>
<th className="px-3 py-3">Joined</th>
<th className="px-3 py-3">Goal contribution</th>
</tr>
</thead>
<tbody className="divide-y divide-sand-200">
{selectedWorkspace.members.map((member) => (
<tr
                          key={member.userId}
                          className="hover:bg-sand-50"
                        >
<td className="px-3 py-3 font-medium text-ink-900">
{member.name}
</td>
<td className="px-3 py-3 text-ink-500">
{member.userId}
</td>
<td className="px-3 py-3">
<Badge
tone={
member.role === "Owner"
? "gold"
: "neutral"
}
>
{member.role}
</Badge>
</td>
<td className="px-3 py-3 text-ink-600">
{new Date(member.joinedAt).toLocaleDateString()}
</td>
<td className="px-3 py-3 tabular-nums">
{member.participationPercentage.toFixed(2)}%
</td>
</tr>
))}
</tbody>
</table>
</div>
)}
</div>

{selectedWorkspace.workspace.type === "Organization" && (
<div className="rounded-xl border border-sand-200 bg-sand-50 p-4">
<div className="mb-4">
<h4 className="font-semibold text-ink-900">
Transfer ownership
</h4>
<p className="mt-1 text-sm text-ink-500">
The new owner must already be an active member of this
workspace.
</p>
</div>

<div className="flex flex-col gap-3 sm:flex-row sm:items-end">
<div className="flex-1">
<Field
                      label="New owner"
                      htmlFor="new-workspace-owner"
                    >
<Select
id="new-workspace-owner"
value={newOwnerId}
onChange={(event) =>
setNewOwnerId(event.target.value)
}
>
<option value="">Select a member</option>
{selectedWorkspace.members
.filter((member) => member.role === "Member")
.map((member) => (
<option
                              key={member.userId}
                              value={member.userId}
                            >
{member.name}
</option>
))}
</Select>
</Field>
</div>

<Button
type="button"
variant="danger"
onClick={() => void handleTransferOwnership()}
disabled={!newOwnerId || isTransferring}
isLoading={isTransferring}
>
Transfer ownership
</Button>
</div>
</div>
)}
</>
)}
</Card>

<Card padding="lg" className="space-y-5">
<div>
<h3 className="text-lg font-semibold text-ink-900">
Automatic ownership transfer
</h3>
<p className="mt-1 text-sm text-ink-500">
Configure the inactivity policy used by the platform when
automatically transferring organization workspace ownership.
</p>
</div>

{isSettingsLoading ? (
<div className="flex justify-center py-8">
<Spinner />
</div>
) : settings ? (
<form
onSubmit={(event) => void handleSaveSettings(event)}
className="space-y-4"
>
<label className="flex cursor-pointer items-start gap-3 rounded-lg border border-sand-200 p-4">
<input
type="checkbox"
className="mt-1 h-4 w-4 accent-money-600"
checked={settings.enabled}
onChange={(event) =>
setSettings({
...settings,
enabled: event.target.checked,
})
}
/>
<span>
<span className="block font-medium text-ink-900">
Enable automatic ownership transfer
</span>
<span className="mt-1 block text-sm text-ink-500">
Allow the platform to transfer organization ownership
after the configured inactivity period.
</span>
</span>
</label>

<div className="max-w-xs">
<Field
                label="Inactivity period (days)"
                htmlFor="ownership-inactivity-days"
              >
<Input
id="ownership-inactivity-days"
type="number"
min="1"
step="1"
required
value={settings.inactivityDays}
onChange={(event) =>
setSettings({
...settings,
inactivityDays: Number(event.target.value),
})
}
/>
</Field>
</div>

<Button
type="submit"
disabled={
isSavingSettings ||
!Number.isInteger(settings.inactivityDays) ||
settings.inactivityDays < 1
}
isLoading={isSavingSettings}
>
Save settings
</Button>
</form>
) : (
<EmptyState
            title="Settings unavailable"
            description="Ownership settings could not be loaded."
          />
)}

{settingsError && <Alert tone="error">{settingsError}</Alert>}
</Card>
</section>
);
}