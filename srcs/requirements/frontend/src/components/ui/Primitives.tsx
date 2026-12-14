import { useEffect } from "react";
import type {
	ButtonHTMLAttributes,
	ComponentPropsWithoutRef,
	InputHTMLAttributes,
	ReactNode,
	SelectHTMLAttributes,
	TextareaHTMLAttributes,
} from "react";
import { cn } from "../../lib/cn";

/* -------------------------------------------------------------------------- */
/* Button                                                                     */
/* -------------------------------------------------------------------------- */

type ButtonVariant = "primary" | "secondary" | "danger" | "ghost";
type ButtonSize = "sm" | "md" | "lg";

const buttonVariants: Record<ButtonVariant, string> = {
	primary:
		"bg-money-600 text-white shadow-sm hover:bg-money-700 focus-visible:ring-money-500",
	secondary:
		"bg-white text-ink-700 ring-1 ring-inset ring-ink-200 hover:bg-sand-50 focus-visible:ring-money-500",
	danger:
		"bg-danger-600 text-white shadow-sm hover:bg-danger-700 focus-visible:ring-danger-500",
	ghost:
		"bg-transparent text-ink-600 hover:bg-ink-100 hover:text-ink-900 focus-visible:ring-money-500",
};

const buttonSizes: Record<ButtonSize, string> = {
	sm: "px-3 py-1.5 text-xs",
	md: "px-4 py-2.5 text-sm",
	lg: "px-5 py-3 text-base",
};

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
	variant?: ButtonVariant;
	size?: ButtonSize;
	isLoading?: boolean;
}

/** Primary buttons are green on purpose: green = the action we want users to take. */
export function Button({
	variant = "primary",
	size = "md",
	isLoading = false,
	className,
	children,
	disabled,
	type = "button",
	...props
}: ButtonProps) {
	return (
		<button
			{...props}
			type={type}
			disabled={disabled || isLoading}
			aria-busy={isLoading || undefined}
			className={cn(
				"inline-flex items-center justify-center gap-2 rounded-xl font-semibold transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 disabled:opacity-60",
				buttonVariants[variant],
				buttonSizes[size],
				className
			)}
		>
			{isLoading && <Spinner className="h-4 w-4" />}
			{children}
		</button>
	);
}

/* -------------------------------------------------------------------------- */
/* Surfaces                                                                   */
/* -------------------------------------------------------------------------- */

type CardPadding = "none" | "sm" | "md" | "lg";

const cardPadding: Record<CardPadding, string> = {
	none: "",
	sm: "p-4",
	md: "p-5 sm:p-6",
	lg: "p-6 sm:p-8",
};

interface CardProps extends ComponentPropsWithoutRef<"section"> {
	padding?: CardPadding;
}

export function Card({ padding = "md", className, children, ...props }: CardProps) {
	return (
		<section
			{...props}
			className={cn(
				"rounded-card border border-ink-100 bg-white shadow-card",
				cardPadding[padding],
				className
			)}
		>
			{children}
		</section>
	);
}

interface PageHeaderProps {
	title: ReactNode;
	description?: ReactNode;
	actions?: ReactNode;
}

export function PageHeader({ title, description, actions }: PageHeaderProps) {
	return (
		<div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
			<div className="min-w-0">
				<h1 className="truncate text-2xl sm:text-3xl">{title}</h1>
				{description && (
					<p className="mt-1 text-sm text-ink-500">{description}</p>
				)}
			</div>
			{actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
		</div>
	);
}

/* -------------------------------------------------------------------------- */
/* Badges + alerts                                                            */
/* -------------------------------------------------------------------------- */

type BadgeTone = "neutral" | "success" | "danger" | "warning" | "info" | "gold";

const badgeTones: Record<BadgeTone, string> = {
	neutral: "bg-ink-100 text-ink-700 ring-ink-200",
	success: "bg-money-50 text-money-700 ring-money-200",
	danger: "bg-danger-50 text-danger-700 ring-danger-200",
	warning: "bg-warning-50 text-warning-700 ring-warning-200",
	info: "bg-info-50 text-info-700 ring-info-200",
	gold: "bg-brand-50 text-brand-800 ring-brand-200",
};

interface BadgeProps {
	tone?: BadgeTone;
	className?: string;
	children: ReactNode;
}

export function Badge({ tone = "neutral", className, children }: BadgeProps) {
	return (
		<span
			className={cn(
				"inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-semibold ring-1 ring-inset",
				badgeTones[tone],
				className
			)}
		>
			{children}
		</span>
	);
}

type AlertTone = "error" | "success" | "warning" | "info";

const alertTones: Record<AlertTone, string> = {
	error: "border-danger-200 bg-danger-50 text-danger-700",
	success: "border-money-200 bg-money-50 text-money-700",
	warning: "border-warning-200 bg-warning-50 text-warning-700",
	info: "border-info-200 bg-info-50 text-info-700",
};

const alertIcons: Record<AlertTone, string> = {
	error: "!",
	success: "✓",
	warning: "!",
	info: "i",
};

interface AlertProps {
	tone?: AlertTone;
	title?: string;
	role?: "alert" | "status";
	className?: string;
	children: ReactNode;
}

export function Alert({
	tone = "error",
	title,
	role,
	className,
	children,
}: AlertProps) {
	return (
		<div
			role={role ?? (tone === "error" ? "alert" : "status")}
			className={cn(
				"flex items-start gap-3 rounded-xl border px-4 py-3 text-sm",
				alertTones[tone],
				className
			)}
		>
			<span
				aria-hidden="true"
				className="mt-0.5 grid h-5 w-5 shrink-0 place-items-center rounded-full bg-white/70 text-xs font-bold"
			>
				{alertIcons[tone]}
			</span>
			<div className="min-w-0">
				{title && <p className="font-semibold">{title}</p>}
				<div className={cn(title && "mt-0.5")}>{children}</div>
			</div>
		</div>
	);
}

/* -------------------------------------------------------------------------- */
/* Form controls                                                              */
/* -------------------------------------------------------------------------- */

interface FieldProps {
	label: string;
	htmlFor: string;
	hint?: ReactNode;
	error?: string | null;
	required?: boolean;
	className?: string;
	children: ReactNode;
}

export function Field({
	label,
	htmlFor,
	hint,
	error,
	required,
	className,
	children,
}: FieldProps) {
	return (
		<div className={cn("space-y-1.5", className)}>
			<label htmlFor={htmlFor} className="block">
				{label}
				{required && <span className="text-danger-600"> *</span>}
			</label>
			{children}
			{error ? (
				<p className="text-xs font-semibold text-danger-600">{error}</p>
			) : (
				hint && <p className="text-xs text-ink-500">{hint}</p>
			)}
		</div>
	);
}

export function Input({
	className,
	...props
}: InputHTMLAttributes<HTMLInputElement>) {
	return <input {...props} className={cn(className)} />;
}

export function Select({
	className,
	...props
}: SelectHTMLAttributes<HTMLSelectElement>) {
	return <select {...props} className={cn(className)} />;
}

export function Textarea({
	className,
	...props
}: TextareaHTMLAttributes<HTMLTextAreaElement>) {
	return <textarea {...props} className={cn(className)} />;
}

/* -------------------------------------------------------------------------- */
/* Feedback                                                                   */
/* -------------------------------------------------------------------------- */

export function Spinner({ className }: { className?: string }) {
	return (
		<span
			aria-hidden="true"
			className={cn(
				"inline-block h-4 w-4 animate-spin rounded-full border-2 border-current border-r-transparent",
				className
			)}
		/>
	);
}

interface EmptyStateProps {
	title: string;
	description?: ReactNode;
	image?: string;
	imageAlt?: string;
	action?: ReactNode;
	className?: string;
}

export function EmptyState({
	title,
	description,
	image,
	imageAlt,
	action,
	className,
}: EmptyStateProps) {
	return (
		<div
			className={cn(
				"flex flex-col items-center justify-center rounded-card border border-dashed border-ink-200 bg-white/70 px-6 py-10 text-center",
				className
			)}
		>
			{image && (
				<img
					src={image}
					alt={imageAlt ?? ""}
					aria-hidden={imageAlt ? undefined : true}
					loading="lazy"
					className="mb-4 h-24 w-24 rounded-2xl object-contain ring-1 ring-ink-100"
				/>
			)}
			<h3 className="text-base">{title}</h3>
			{description && (
				<p className="mt-1 max-w-md text-sm text-ink-500">{description}</p>
			)}
			{action && <div className="mt-4">{action}</div>}
		</div>
	);
}

/* -------------------------------------------------------------------------- */
/* Data display                                                               */
/* -------------------------------------------------------------------------- */

type ProgressTone = "auto" | "success" | "warning" | "danger";

const progressFills: Record<Exclude<ProgressTone, "auto">, string> = {
	success: "bg-money-500",
	warning: "bg-warning-500",
	danger: "bg-danger-500",
};

interface ProgressBarProps {
	value: number;
	label?: string;
	showValue?: boolean;
	tone?: ProgressTone;
	className?: string;
}

export function ProgressBar({
	value,
	label,
	showValue = true,
	tone = "auto",
	className,
}: ProgressBarProps) {
	const clamped = Math.max(0, Math.min(100, Math.round(value)));
	const resolvedTone =
		tone === "auto"
			? clamped >= 100
				? "danger"
				: clamped >= 80
					? "warning"
					: "success"
			: tone;

	return (
		<div className={cn("space-y-1.5", className)}>
			{(label || showValue) && (
				<div className="flex items-center justify-between gap-3 text-xs">
					<span className="font-semibold text-ink-500">{label}</span>
					{showValue && (
						<span className="font-bold tabular-nums text-ink-700">{clamped}%</span>
					)}
				</div>
			)}
			<div
				role="progressbar"
				aria-valuemin={0}
				aria-valuemax={100}
				aria-valuenow={clamped}
				aria-label={label ?? "Progress"}
				className="h-2.5 w-full overflow-hidden rounded-full bg-ink-100"
			>
				<div
					className={cn("h-full rounded-full transition-all", progressFills[resolvedTone])}
					style={{ width: `${clamped}%` }}
				/>
			</div>
		</div>
	);
}

type StatTone = "success" | "danger" | "info" | "gold" | "neutral";

const statValueTones: Record<StatTone, string> = {
	success: "text-money-700",
	danger: "text-danger-600",
	info: "text-info-700",
	gold: "text-brand-700",
	neutral: "text-ink-900",
};

interface StatCardProps {
	label: string;
	value: ReactNode;
	hint?: ReactNode;
	tone?: StatTone;
	icon?: string;
	className?: string;
}

export function StatCard({
	label,
	value,
	hint,
	tone = "neutral",
	icon,
	className,
}: StatCardProps) {
	return (
		<Card className={cn("relative overflow-hidden", className)}>
			<div className="flex items-start justify-between gap-3">
				<p className="min-h-8 min-w-0 text-xs font-semibold uppercase tracking-wide text-ink-500">
					{label}
				</p>
				{icon && (
					<img
						src={icon}
						alt=""
						aria-hidden="true"
						loading="lazy"
						className="h-10 w-10 shrink-0 rounded-xl object-contain ring-1 ring-ink-100"
					/>
				)}
			</div>
			<p
				className={cn(
					"mt-2 truncate text-2xl font-bold tabular-nums",
					statValueTones[tone]
				)}
			>
				{value}
			</p>
			{hint && <p className="mt-1 text-xs text-ink-500">{hint}</p>}
		</Card>
	);
}

/* -------------------------------------------------------------------------- */
/* Modal                                                                      */
/* -------------------------------------------------------------------------- */

interface ModalProps {
	open: boolean;
	title: string;
	onClose: () => void;
	children: ReactNode;
}

export function Modal({ open, title, onClose, children }: ModalProps) {
	useEffect(() => {
		if (!open) return;

		const previousOverflow = document.body.style.overflow;
		document.body.style.overflow = "hidden";

		const onKeyDown = (event: KeyboardEvent) => {
			if (event.key === "Escape") onClose();
		};
		document.addEventListener("keydown", onKeyDown);

		return () => {
			document.body.style.overflow = previousOverflow;
			document.removeEventListener("keydown", onKeyDown);
		};
	}, [open, onClose]);

	if (!open) return null;

	return (
		<div
			role="presentation"
			onMouseDown={(event) => {
				if (event.target === event.currentTarget) onClose();
			}}
			className="fixed inset-0 z-50 flex items-end justify-center bg-ink-900/50 p-4 backdrop-blur-sm sm:items-center"
		>
			<div
				role="dialog"
				aria-modal="true"
				aria-labelledby="app-modal-title"
				className="max-h-[calc(100dvh-2rem)] w-full max-w-lg overflow-y-auto overscroll-contain rounded-card bg-white p-5 shadow-float sm:p-6"
			>
				<div className="flex items-start justify-between gap-4">
					<h2 id="app-modal-title" className="text-lg">
						{title}
					</h2>
					<Button
						variant="ghost"
						size="sm"
						onClick={onClose}
						aria-label="Close dialog"
						className="px-2 text-base"
					>
						✕
					</Button>
				</div>
				<div className="mt-4">{children}</div>
			</div>
		</div>
	);
}
