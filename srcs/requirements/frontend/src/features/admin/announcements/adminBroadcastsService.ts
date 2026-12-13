import { http } from "../../../api/http";
import type {
  AdminBroadcastRequest,
  AdminBroadcastResult,
} from "./types";

export const adminBroadcastsService = {
  send: (request: AdminBroadcastRequest) =>
    http<AdminBroadcastResult>("/admin/broadcasts", {
      method: "POST",
      body: JSON.stringify(request),
    }),
};