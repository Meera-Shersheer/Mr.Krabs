
import { useCallback, useEffect, useState } from "react";
import type { FormEvent } from "react";
import { getFriendlyErrorMessage } from "../../../api/http";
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

const loadWorkspaces = useCallback(() => {
  return adminWorkspacesService
    .getWorkspaces()
    .then((result) => {
      setError(null);
      setWorkspaces(result);
    })
    .catch((err: unknown) => {
      setError(getFriendlyErrorMessage(err));
    })
    .finally(() => {
      setIsLoading(false);
    });
}, []);

const loadSettings = useCallback(() => {
  return adminWorkspacesService
    .getOwnershipSettings()
    .then((result) => {
      setSettingsError(null);
      setSettings(result);
    })
    .catch((err: unknown) => {
      setSettingsError(getFriendlyErrorMessage(err));
    })
    .finally(() => {
      setIsSettingsLoading(false);
    });
}, []);

const loadDetails = useCallback((id: number) => {
  return adminWorkspacesService
    .getWorkspace(id)
    .then((result) => {
      setError(null);
      setDetails(result);
    })
    .catch((err: unknown) => {
      setError(getFriendlyErrorMessage(err));
    });
}, []);

useEffect(() => {
  void loadWorkspaces();
  void loadSettings();
}, [loadWorkspaces, loadSettings]);

useEffect(() => {
  if (selectedId !== null) {
    void loadDetails(selectedId);
  }
}, [selectedId, loadDetails]);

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

      await loadDetails(details.workspace.id);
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
    <section>
      <header>
        <h2>Workspace management</h2>
        <p>Review platform workspaces, membership, and ownership.</p>

        <button
			  type="button"
			  onClick={handleRefresh}
			  disabled={isLoading || isSettingsLoading}
			>
			  Refresh
			</button>
      </header>

      {error && <p role="alert">{error}</p>}
      {message && <p role="status">{message}</p>}

      <section aria-label="Workspace list">
        <h3>Workspaces ({workspaces.length})</h3>

        <div>
          <label htmlFor="workspace-search">Search</label>
          <input
            id="workspace-search"
            type="search"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder="Search by workspace, owner, or ID"
          />

          <label htmlFor="workspace-filter">Workspace type</label>
          <select
            id="workspace-filter"
            value={filter}
            onChange={(event) =>
              setFilter(event.target.value as WorkspaceFilter)
            }
          >
            <option value="All">All types</option>
            <option value="Personal">Personal</option>
            <option value="Organization">Organization</option>
          </select>
        </div>

        {isLoading ? (
          <p>Loading workspaces...</p>
        ) : filteredWorkspaces.length === 0 ? (
          <p>No workspaces match your search.</p>
        ) : (
          <div style={{ overflowX: "auto" }}>
            <table>
              <thead>
                <tr>
                  <th scope="col">Workspace</th>
                  <th scope="col">Type</th>
                  <th scope="col">Owner</th>
                  <th scope="col">Members</th>
                  <th scope="col">Active shared goals</th>
                  <th scope="col">Created</th>
                  <th scope="col">Details</th>
                </tr>
              </thead>
              <tbody>
                {filteredWorkspaces.map((workspace) => (
                  <tr key={workspace.id}>
                    <td>{workspace.name}</td>
                    <td>{workspace.type}</td>
                    <td>{workspace.owner?.name ?? "No owner"}</td>
                    <td>{workspace.memberCount}</td>
                    <td>{workspace.activeSharedGoals}</td>
                    <td>
                      {new Date(workspace.createdAt).toLocaleDateString()}
                    </td>
                    <td>
                      <button
                        type="button"
                        onClick={() => setSelectedId(workspace.id)}
                        aria-pressed={selectedId === workspace.id}
                      >
                        {selectedId === workspace.id ? "Selected" : "View"}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section aria-label="Selected workspace details">
        <h3>Workspace details</h3>

       	{!selectedWorkspace ? (
		  <p>
		    {selectedId === null
		      ? "Select a workspace to view its members."
		      : "Loading workspace details..."}
		  </p>
		) : (
          <>
            <h4>{selectedWorkspace.workspace.name}</h4>
            <dl>
              <dt>Workspace ID</dt>
              <dd>{selectedWorkspace.workspace.id}</dd>

              <dt>Type</dt>
              <dd>{selectedWorkspace.workspace.type}</dd>

              <dt>Owner</dt>
              <dd>
                {selectedWorkspace.workspace.owner?.name ?? "No owner"}
              </dd>

              <dt>Members</dt>
              <dd>{selectedWorkspace.members.length}</dd>
            </dl>

            <h4>Members</h4>

            {selectedWorkspace.members.length === 0 ? (
              <p>This workspace has no members.</p>
            ) : (
              <div style={{ overflowX: "auto" }}>
                <table>
                  <thead>
                    <tr>
                      <th scope="col">Name</th>
                      <th scope="col">User ID</th>
                      <th scope="col">Role</th>
                      <th scope="col">Joined</th>
                      <th scope="col">Goal contribution</th>
                    </tr>
                  </thead>
                  <tbody>
                    {selectedWorkspace.members.map((member) => (
                      <tr key={member.userId}>
                        <td>{member.name}</td>
                        <td>{member.userId}</td>
                        <td>{member.role}</td>
                        <td>
                          {new Date(member.joinedAt).toLocaleDateString()}
                        </td>
                        <td>{member.participationPercentage.toFixed(2)}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {selectedWorkspace.workspace.type === "Organization" && (
              <section>
                <h4>Transfer ownership</h4>
                <p>
                  The new owner must already be an active member of this
                  workspace.
                </p>

                <label htmlFor="new-workspace-owner">
                  New owner
                </label>
                <select
                  id="new-workspace-owner"
                  value={newOwnerId}
                  onChange={(event) => setNewOwnerId(event.target.value)}
                >
                  <option value="">Select a member</option>
                  {selectedWorkspace.members
                    .filter((member) => member.role === "Member")
                    .map((member) => (
                      <option key={member.userId} value={member.userId}>
                        {member.name}
                      </option>
                    ))}
                </select>

                <button
                  type="button"
                  onClick={() => void handleTransferOwnership()}
                  disabled={!newOwnerId || isTransferring}
                >
                  {isTransferring
                    ? "Transferring..."
                    : "Transfer ownership"}
                </button>
              </section>
            )}
          </>
        )}
      </section>

      <section aria-label="Automatic ownership settings">
        <h3>Automatic ownership transfer</h3>
        <p>
          Configure the inactivity policy used by the platform when
          automatically transferring organization workspace ownership.
        </p>

        {isSettingsLoading ? (
          <p>Loading ownership settings...</p>
        ) : settings ? (
          <form onSubmit={(event) => void handleSaveSettings(event)}>
            <label>
              <input
                type="checkbox"
                checked={settings.enabled}
                onChange={(event) =>
                  setSettings({
                    ...settings,
                    enabled: event.target.checked,
                  })
                }
              />
              Enable automatic ownership transfer
            </label>

            <div>
              <label htmlFor="ownership-inactivity-days">
                Inactivity period (days)
              </label>
              <input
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
            </div>

            <button
              type="submit"
              disabled={
                isSavingSettings ||
                !Number.isInteger(settings.inactivityDays) ||
                settings.inactivityDays < 1
              }
            >
              {isSavingSettings ? "Saving..." : "Save settings"}
            </button>
          </form>
        ) : (
          <p>Ownership settings are unavailable.</p>
        )}

        {settingsError && <p role="alert">{settingsError}</p>}
      </section>
    </section>
  );
}
