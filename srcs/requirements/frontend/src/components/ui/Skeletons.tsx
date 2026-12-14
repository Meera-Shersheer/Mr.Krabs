import type { ReactNode } from "react";
import { cn } from "../../lib/cn";

/* -------------------------------------------------------------------------- */
/* Base shapes                                                                */
/* -------------------------------------------------------------------------- */

export function Skeleton({ className }: { className?: string }) {
	return (
		<div
			aria-hidden="true"
			className={cn(
				"animate-pulse rounded-lg bg-ink-200/80 motion-reduce:animate-none",
				className
			)}
		/>
	);
}

export function SkeletonText({
	lines = 3,
	className,
}: {
	lines?: number;
	className?: string;
}) {
	return (
		<div className={cn("space-y-2", className)}>
			{Array.from({ length: lines }).map((_, index) => (
				<Skeleton
					key={index}
					className={cn("h-3", index === lines - 1 ? "w-2/3" : "w-full")}
				/>
			))}
		</div>
	);
}

export function SkeletonCard({ className }: { className?: string }) {
	return (
		<div
			className={cn(
				"rounded-card border border-ink-100 bg-white p-5 shadow-card",
				className
			)}
		>
			<Skeleton className="h-3 w-24" />
			<Skeleton className="mt-3 h-7 w-32" />
		</div>
	);
}

export function SkeletonList({
	rows = 5,
	className,
}: {
	rows?: number;
	className?: string;
}) {
	return (
		<div
			className={cn(
				"divide-y divide-ink-100 overflow-hidden rounded-card border border-ink-100 bg-white",
				className
			)}
		>
			{Array.from({ length: rows }).map((_, index) => (
				<div key={index} className="flex items-center gap-3 p-4 sm:p-5">
					<Skeleton className="h-10 w-10 shrink-0 rounded-full" />
					<div className="min-w-0 flex-1 space-y-2">
						<Skeleton className="h-3.5 w-1/3" />
						<Skeleton className="h-3 w-1/2" />
					</div>
					<Skeleton className="h-8 w-20 shrink-0" />
				</div>
			))}
		</div>
	);
}

export function SkeletonChart({ className }: { className?: string }) {
	return (
		<div
			className={cn(
				"rounded-card border border-ink-100 bg-white p-5 shadow-card",
				className
			)}
		>
			<Skeleton className="h-4 w-44" />
			<Skeleton className="mt-4 h-64 w-full" />
		</div>
	);
}

/* -------------------------------------------------------------------------- */
/* Page-shaped skeletons                                                      */
/* -------------------------------------------------------------------------- */

function LoadingRegion({
	label,
	children,
}: {
	label: string;
	children: ReactNode;
}) {
	return (
		<div role="status" aria-label={label}>
			{children}
			<span className="sr-only">{label}…</span>
		</div>
	);
}

export function PageSkeleton({
	rows = 5,
	showFilters = true,
}: {
	rows?: number;
	showFilters?: boolean;
}) {
	return (
		<LoadingRegion label="Loading page">
			<div className="space-y-6">
				<div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
					<div className="space-y-2">
						<Skeleton className="h-8 w-56" />
						<Skeleton className="h-3 w-72 max-w-full" />
					</div>
					<Skeleton className="h-9 w-28" />
				</div>

				<SkeletonCard className="h-28" />

				{showFilters && <SkeletonCard className="h-40" />}

				<div className="space-y-3">
					<Skeleton className="h-5 w-40" />
					<SkeletonList rows={rows} />
				</div>
			</div>
		</LoadingRegion>
	);
}

export function DashboardSkeleton({ showHeader = true }: { showHeader?: boolean }) {
	return (
		<LoadingRegion label="Loading dashboard">
			<div className="space-y-6">
				{showHeader && (
					<div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
						<div className="space-y-2">
							<Skeleton className="h-8 w-64" />
							<Skeleton className="h-3 w-80 max-w-full" />
						</div>
						<Skeleton className="h-9 w-56" />
					</div>
				)}

				<SkeletonCard className="h-32" />

				<div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-5">
					{Array.from({ length: 5 }).map((_, index) => (
						<SkeletonCard key={index} className="h-28" />
					))}
				</div>

				<div className="grid gap-5 xl:grid-cols-2">
					<SkeletonChart />
					<SkeletonChart />
					<SkeletonChart className="xl:col-span-2" />
				</div>
			</div>
		</LoadingRegion>
	);
}

export function AuthSkeleton() {
	return (
		<LoadingRegion label="Loading account">
			<div className="grid min-h-screen bg-sand-100 lg:grid-cols-2">
				<div className="hidden bg-ink-900 p-12 lg:block">
					<div className="flex items-center gap-3">
						<Skeleton className="h-11 w-11 rounded-xl bg-white/20" />
						<Skeleton className="h-5 w-36 bg-white/20" />
					</div>
					<Skeleton className="mx-auto mt-24 h-72 w-64 bg-white/15" />
				</div>
				<div className="flex items-center justify-center px-4 py-10">
					<div className="w-full max-w-md rounded-card border border-ink-100 bg-white p-8 shadow-card">
						<Skeleton className="h-8 w-48" />
						<Skeleton className="mt-3 h-3 w-64" />
						<div className="mt-8 space-y-5">
							<Skeleton className="h-11 w-full" />
							<Skeleton className="h-11 w-full" />
							<Skeleton className="h-11 w-full" />
							<Skeleton className="h-11 w-32" />
						</div>
					</div>
				</div>
			</div>
		</LoadingRegion>
	);
}

export function AppShellSkeleton() {
	return (
		<LoadingRegion label="Loading application">
			<div className="min-h-screen bg-sand-100">
				<div className="border-b border-sand-200 bg-sand-50">
					<div className="mx-auto flex max-w-7xl items-center justify-between px-4 py-3 sm:px-6 lg:px-8">
						<div className="flex items-center gap-3">
							<Skeleton className="h-10 w-10 rounded-xl" />
							<Skeleton className="h-5 w-32" />
						</div>
						<Skeleton className="h-9 w-24" />
					</div>
				</div>
				<div className="mx-auto max-w-7xl px-4 py-6 sm:px-6 lg:px-8">
					<PageSkeleton />
				</div>
			</div>
		</LoadingRegion>
	);
}
