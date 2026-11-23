// features/workspaces/workspaceService.ts
import { http } from "../../api/http";
import { rowVersionToBytes } from "../../lib/rowVersion";
import type { Workspace, CreateWorkspaceDto, UpdateWorkspaceDto } from "./types";

const BASE = "/workspaces";

const getPersonal = () => http<Workspace>(`${BASE}/personal`);
const getOrganizations = () => http<Workspace[]>(`${BASE}/organizations`);

export const workspaceService = {
	getPersonal,
	getOrganizations,

	// The API splits workspaces into two endpoints; the UI wants one list.
	getAll: async (): Promise<Workspace[]> => {
		const [personal, organizations] = await Promise.all([
			getPersonal(),
			getOrganizations(),
		]);
		return [personal, ...organizations];
	},

	getById: (id: number) => http<Workspace>(`${BASE}/${id}`),

	create: (dto: CreateWorkspaceDto) =>
		http<Workspace>(BASE, {
			method: "POST",
			body: JSON.stringify(dto),
		}),

	update: (id: number, dto: UpdateWorkspaceDto) =>
		http<void>(`${BASE}/${id}`, {
			method: "PUT",
			body: JSON.stringify(dto),
		}),

	// DELETE takes the rowversion from the query string, not the body.
	remove: (id: number, rowVersion: string) => {
		const params = new URLSearchParams();
		for (const byte of rowVersionToBytes(rowVersion)) {
			params.append("rowVersion", String(byte));
		}
		return http<void>(`${BASE}/${id}?${params.toString()}`, {
			method: "DELETE",
		});
	},
};
