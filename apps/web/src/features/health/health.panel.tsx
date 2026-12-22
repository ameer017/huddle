"use client";

import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { Skeleton } from "@/components/ui/ui.skeleton";
import { StatusDot, toneSurface, toneText } from "@/components/ui/ui.status-dot";
import { cx } from "@/lib/lib.cx";
import type { HealthView } from "./health.view";

function formatTime(date: Date): string {
  return date.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit", second: "2-digit" });
}

export function HealthPanel({
  view,
  checking,
  checkedAt,
  onRefresh,
  titleId,
  compact = false,
}: {
  view: HealthView;
  checking: boolean;
  checkedAt: Date | null;
  onRefresh: () => void;
  titleId: string;
  compact?: boolean;
}) {
  return (
    <div className={cx("flex flex-col", compact ? "gap-3" : "gap-4")}>
      <div>
        <h2 id={titleId} className={cx("font-extrabold text-fg", compact ? "text-base" : "text-lg")}>
          Developer status
        </h2>
        <p className="mt-0.5 text-[13px] text-muted">Development build only. Hidden in production.</p>
      </div>

      <div role="status" aria-live="polite" className={cx("flex items-center gap-3 rounded-2xl", compact ? "px-3 py-2.5" : "p-3.5", toneSurface[view.tone])}>
        <StatusDot tone={view.tone} halo pulse={view.state === "checking"} />
        <div className="min-w-0 flex-1">
          <p className={cx("font-extrabold", compact ? "text-sm" : "text-[15px]", view.tone === "unknown" ? "text-fg" : toneText[view.tone])}>
            {view.title}
          </p>
          <p className="mt-0.5 text-[13px] text-muted">{view.detail}</p>
          {view.correlationId ? (
            <p className="mt-1 break-all font-mono text-xs text-muted">Correlation ID {view.correlationId}</p>
          ) : null}
        </div>
      </div>

      <ul className="flex flex-col" aria-label="Services">
        {view.rows.map((row) => (
          <li
            key={row.id}
            className={cx("flex items-center justify-between gap-3 border-b border-line", compact ? "min-h-9 text-[13px]" : "min-h-[46px] text-sm")}
          >
            <span className="font-semibold text-fg">{row.name}</span>
            {row.pending ? (
              <span className="inline-flex items-center gap-2 text-[13px] font-bold text-muted">
                <span className="sr-only">{row.status}</span>
                <Skeleton className="h-3 w-16" />
              </span>
            ) : (
              <span className={cx("inline-flex items-center gap-2 font-bold", compact ? "text-[13px]" : "text-[13px]", toneText[row.tone])}>
                <StatusDot tone={row.tone} size="sm" />
                {row.status}
              </span>
            )}
          </li>
        ))}
      </ul>

      <div className="flex items-center justify-between gap-3">
        <span className="text-xs text-muted">
          {checking ? "Checking…" : checkedAt ? `Checked at ${formatTime(checkedAt)}` : ""}
        </span>
        <Button variant="secondary" size="md" onClick={onRefresh} loading={checking} className={compact ? "h-9 px-3 text-[13px]" : undefined}>
          {checking ? null : <Icon name="refresh" size={16} strokeWidth={2.2} />}
          Check again
        </Button>
      </div>
    </div>
  );
}
