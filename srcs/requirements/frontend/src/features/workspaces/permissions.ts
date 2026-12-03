import type { Workspace } from "./types";

interface UserIdentity {
	id: string;
}

interface CreatedItem {
	createdByUserId: string;
}

export function canModify(
	item: CreatedItem,
	user: UserIdentity | null,
	workspace: Workspace
): boolean {
	return workspace.isOwner || item.createdByUserId === user?.id;
}
