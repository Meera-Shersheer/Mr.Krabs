const STORAGE_KEY_PREFIX = "lastWorkspace:";

function storageKey(userId: string): string {
	return `${STORAGE_KEY_PREFIX}${userId}`;
}

function parseWorkspaceId(value: string | null): number | null {
	if (!value || !/^[1-9]\d*$/.test(value)) return null;
	const id = Number(value);
	return Number.isSafeInteger(id) ? id : null;
}

export function readLastWorkspaceId(userId: string): number | null {
	try {
		return parseWorkspaceId(localStorage.getItem(storageKey(userId)));
	} catch {
		return null;
	}
}

export function writeLastWorkspaceId(userId: string, workspaceId: number): void {
	try {
		localStorage.setItem(storageKey(userId), String(workspaceId));
	} catch {
		// Storage may be unavailable; in-memory workspace selection still works.
	}
}

export function clearLastWorkspaceId(userId: string): void {
	try {
		localStorage.removeItem(storageKey(userId));
	} catch {
		// Storage may be unavailable; in-memory workspace selection still works.
	}
}

export function getLastWorkspaceStorageKey(userId: string): string {
	return storageKey(userId);
}

export function parseStoredWorkspaceId(value: string | null): number | null {
	return parseWorkspaceId(value);
}
