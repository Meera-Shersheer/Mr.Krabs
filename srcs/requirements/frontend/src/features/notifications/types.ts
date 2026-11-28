export interface Notification {
	id: number;
	recipientUserId: string;
	actorUserId: string;
	actorUserFullName: string;
	msg: string;
	createdAt: string;
	isRead: boolean;
	rowVersion: string;
}

export interface UpdateNotificationIsReadDto {
	isRead: boolean;
	rowVersion: string;
}
