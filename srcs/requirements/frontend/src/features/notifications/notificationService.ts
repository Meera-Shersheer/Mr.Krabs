// features/notifications/notificationService.ts
import { http } from "../../api/http";
import type { Notification, UpdateNotificationIsReadDto } from "./types";

const BASE = "/notifications";

export const notificationService = {
	getAll: () => http<Notification[]>(BASE),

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
