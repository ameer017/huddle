import type { ReactNode } from "react";
import { cx } from "@/lib/lib.cx";

export function EmptyState({
  visual,
  title,
  description,
  action,
  align = "center",
  className,
}: {
  visual?: ReactNode;
  title: string;
  description: string;
  action?: ReactNode;
  align?: "center" | "start";
  className?: string;
}) {
  return (
    <div className={cx("flex flex-col gap-3", align === "center" ? "items-center text-center" : "items-start", className)}>
      {visual}
      <div>
        <p className="text-[15px] font-bold text-fg">{title}</p>
        <p className="mt-1 text-sm leading-relaxed text-muted">{description}</p>
      </div>
      {action}
    </div>
  );
}
