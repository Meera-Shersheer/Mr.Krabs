
import { createContext } from "react";
import type { Notification, NotificationPage } from "./types";

export interface NotificationsContextValue {
    notifications: Notification[];
    bellNotifications: Notification[];
    result: NotificationPage | null;
    page: number;
    setPage: (page: number) => void;
    pageSize: number;
    changePageSize: (pageSize: number) => void;
    unreadCount: number;
    isLoading: boolean;
    error: string | null;
    refresh: () => Promise<void>;
    markRead: (notification: Notification, isRead: boolean) => Promise<void>;
    remove: (notification: Notification) => Promise<void>;
    markAllRead: () => Promise<void>;
    removeAll: () => Promise<void>;
}

export const NotificationsContext = createContext<NotificationsContextValue | null>(null);
