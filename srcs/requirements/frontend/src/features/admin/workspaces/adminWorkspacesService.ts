import { http } from "../../../api/http";
import type {
  AdminWorkspace,
  AdminWorkspaceDetails,
  WorkspaceOwnershipSettings,
  UpdateWorkspaceOwnershipSettings,
  TransferWorkspaceOwnership,
} from "./types";

const BASE = "/admin/workspaces";

export const adminWorkspacesService = {
  getWorkspaces: () =>
    http<AdminWorkspace[]>(BASE),

  getWorkspace: (id: number) =>
    http<AdminWorkspaceDetails>(`${BASE}/${id}`),

  getOwnershipSettings: () =>
    http<WorkspaceOwnershipSettings>(
      `${BASE}/ownership-settings`
    ),

  updateOwnershipSettings: (
    request: UpdateWorkspaceOwnershipSettings
  ) =>
    http<WorkspaceOwnershipSettings>(
      `${BASE}/ownership-settings`,
      {
        method: "PUT",
        body: JSON.stringify(request),
      }
    ),

  transferOwnership: (
    id: number,
    request: TransferWorkspaceOwnership
  ) =>
    http<void>(`${BASE}/${id}/owner`, {
      method: "POST",
      body: JSON.stringify(request),
    }),
};