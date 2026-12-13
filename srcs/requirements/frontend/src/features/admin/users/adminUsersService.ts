import { http, httpDownload } from "../../../api/http";
import type {
  AdminUser,
  AdminCreateUserRequest,
  AdminCreateUserResponse,
  AdminUpdateUserRequest,
  AdminUpdateRoleRequest,
  AdminUpdateStatusRequest,
  AdminBanUserRequest,
  AdminResetTwoFactorRequest,
} from "./types";

const BASE = "/admin/users";

export const adminUsersService = {
  getUsers: (search = "", role = "") => {
    const params = new URLSearchParams();

    if (search.trim()) params.set("search", search.trim());
    if (role) params.set("role", role);

    const query = params.toString();

    return http<AdminUser[]>(
      query ? `${BASE}?${query}` : BASE
    );
  },

  createUser: (request: AdminCreateUserRequest) =>
    http<AdminCreateUserResponse>(BASE, {
      method: "POST",
      body: JSON.stringify(request),
    }),

  updateUser: (id: string, request: AdminUpdateUserRequest) =>
    http<AdminUser>(`${BASE}/${encodeURIComponent(id)}`, {
      method: "PUT",
      body: JSON.stringify(request),
    }),

  deleteUser: (id: string) =>
    http<void>(`${BASE}/${encodeURIComponent(id)}`, {
      method: "DELETE",
    }),

  updateRole: (id: string, request: AdminUpdateRoleRequest) =>
    http<void>(`${BASE}/${encodeURIComponent(id)}/role`, {
      method: "PUT",
      body: JSON.stringify(request),
    }),

  updateStatus: (id: string, request: AdminUpdateStatusRequest) =>
    http<void>(`${BASE}/${encodeURIComponent(id)}/status`, {
      method: "PUT",
      body: JSON.stringify(request),
    }),

  banUser: (id: string, request: AdminBanUserRequest) =>
    http<void>(`${BASE}/${encodeURIComponent(id)}/ban`, {
      method: "PUT",
      body: JSON.stringify(request),
    }),

  requestPasswordReset: (id: string) =>
    http<void>(`${BASE}/${encodeURIComponent(id)}/reset-password`, {
      method: "POST",
    }),

  resetTwoFactor: (id: string, request: AdminResetTwoFactorRequest) =>
    http<void>(`${BASE}/${encodeURIComponent(id)}/reset-2fa`, {
      method: "POST",
      body: JSON.stringify(request),
    }),

  exportUsers: () =>
    httpDownload(`${BASE}/export`),
};