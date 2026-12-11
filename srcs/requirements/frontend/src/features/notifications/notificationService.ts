// features/notifications/notificationService.ts
import { http } from "../../api/http";
import type { Notification, NotificationPage, UpdateNotificationIsReadDto } from "./types";

const BASE = "/notifications";

export const notificationService = {
	getAll: (page = 1, pageSize = 25) =>
		http<NotificationPage | Notification[]>(`${BASE}?page=${page}&pageSize=${pageSize}`),

	markAllRead: () => http<void>(`${BASE}/read-all`, { method: "PATCH" }),

	removeAll: () => http<void>(`${BASE}/all`, { method: "DELETE" }),

	getById: (id: number) => http<Notification>(`${BASE}/${id}`),

	setRead: (id: number, dto: UpdateNotificationIsReadDto) =>
		http<void>(`${BASE}/${id}/read`, {
			method: "PATCH",
			body: JSON.stringify(dto),
		}),

	// DELETE takes the rowversion from the query string, not the body.
	remove: (id: number, rowVersion: string) => {
		const params = new URLSearchParams();
		params.set("rowVersion", rowVersion);
		return http<void>(`${BASE}/${id}?${params.toString()}`, {
			method: "DELETE",
		});
	},
};
