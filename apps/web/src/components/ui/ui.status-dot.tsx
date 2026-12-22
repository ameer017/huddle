import { cx } from "@/lib/lib.cx";

export type StatusTone = "ok" | "warn" | "danger" | "unknown";

const dot: Record<StatusTone, string> = {
  ok: "bg-ok",
  warn: "bg-warn",
  danger: "bg-danger",
  unknown: "bg-unknown",
};

const ring: Record<StatusTone, string> = {
  ok: "ring-ok-soft",
  warn: "ring-warn-soft",
  danger: "ring-danger-soft",
  unknown: "ring-elevated",
};

export const toneText: Record<StatusTone, string> = {
  ok: "text-ok-fg",
  warn: "text-warn-fg",
  danger: "text-danger-fg",
  unknown: "text-muted",
};

export const toneSurface: Record<StatusTone, string> = {
  ok: "bg-ok-soft",
  warn: "bg-warn-soft",
  danger: "bg-danger-soft",
  unknown: "bg-elevated",
};

export function StatusDot({
  tone,
  size = "md",
  halo = false,
  pulse = false,
}: {
  tone: StatusTone;
  size?: "sm" | "md";
  halo?: boolean;
  pulse?: boolean;
}) {
  return (
    <span
      aria-hidden="true"
      className={cx(
        "inline-block shrink-0 rounded-full",
        size === "sm" ? "size-[7px]" : "size-2",
        dot[tone],
        halo && "ring-[3px]",
        halo && ring[tone],
        pulse && "animate-soft-pulse",
      )}
    />
  );
}
