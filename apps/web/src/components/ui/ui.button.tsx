import type { ButtonHTMLAttributes, ReactNode, Ref } from "react";
import { cx } from "@/lib/lib.cx";

type Variant = "primary" | "secondary" | "ghost" | "feature" | "danger" | "danger-outline";
type Size = "md" | "lg";

const variants: Record<Variant, string> = {
  primary: "bg-accent-fill text-on-accent hover:bg-accent-fill-hover font-extrabold",
  secondary: "bg-elevated text-fg border border-line hover:border-line-strong font-bold",
  ghost: "bg-transparent text-accent hover:bg-accent-soft font-bold",
  // Sits on the deep slate feature card in both themes.
  feature: "bg-cream text-slate hover:bg-sand font-extrabold",
  // Only for actions that can't be undone, like ending a guest session.
  danger: "bg-danger text-on-accent hover:brightness-95 font-extrabold",
  "danger-outline": "bg-transparent text-danger-fg border-[1.5px] border-danger/45 hover:bg-danger-soft font-extrabold",
};

const sizes: Record<Size, string> = {
  md: "h-11 px-4 text-sm rounded-[var(--radius-control)]",
  lg: "h-13 px-6 text-base rounded-2xl",
};

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: Variant;
  size?: Size;
  loading?: boolean;
  /** Visible but not yet usable: stays focusable and announced, unlike `disabled`. */
  unavailable?: boolean;
  trailing?: ReactNode;
  ref?: Ref<HTMLButtonElement>;
};

export function Button({
  variant = "primary",
  size = "md",
  loading = false,
  unavailable = false,
  trailing,
  className,
  children,
  type = "button",
  onClick,
  ...rest
}: ButtonProps) {
  const inert = loading || unavailable;
  return (
    <button
      type={type}
      aria-busy={loading || undefined}
      aria-disabled={inert || undefined}
      onClick={inert ? undefined : onClick}
      className={cx(
        "inline-flex select-none items-center justify-center gap-2 whitespace-nowrap transition-[background-color,border-color,transform] duration-150 active:scale-[0.98]",
        "disabled:cursor-not-allowed disabled:bg-elevated disabled:text-faint disabled:active:scale-100",
        inert && "cursor-not-allowed active:scale-100",
        unavailable && "opacity-90",
        variants[variant],
        sizes[size],
        className,
      )}
      {...rest}
    >
      {loading ? (
        <span
          aria-hidden="true"
          className="size-4 animate-spin rounded-full border-[2.5px] border-current border-t-transparent opacity-80"
        />
      ) : null}
      {children}
      {trailing}
    </button>
  );
}
