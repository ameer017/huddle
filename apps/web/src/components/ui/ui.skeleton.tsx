import { cx } from "@/lib/lib.cx";

export function Skeleton({ className }: { className?: string }) {
  return <span aria-hidden="true" className={cx("block animate-soft-pulse rounded-md bg-elevated", className)} />;
}
