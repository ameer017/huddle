"use client";

import { useCallback, useEffect, useId, useRef, useState } from "react";
import { Icon } from "@/components/ui/ui.icon";
import { StatusDot } from "@/components/ui/ui.status-dot";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { useDevStatus } from "./health.dev-status-provider";
import { HealthPanel } from "./health.panel";

/** Keyboard and focus handling shared by the sheet and the popover. */
function useDisclosure() {
  const [open, setOpen] = useState(false);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const panelRef = useRef<HTMLDivElement>(null);

  const close = useCallback(() => {
    setOpen(false);
    triggerRef.current?.focus();
  }, []);

  useEffect(() => {
    if (!open) return;
    panelRef.current?.querySelector<HTMLElement>("[data-autofocus]")?.focus();
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") close();
    };
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [open, close]);

  return { open, setOpen, close, triggerRef, panelRef };
}

/** Mobile: a small chip in the header that opens a bottom sheet. */
export function DevStatusChip() {
  const status = useDevStatus();
  const { open, setOpen, close, triggerRef, panelRef } = useDisclosure();
  const titleId = useId();
  const { t } = useInternationalization();
  if (!status) return null;
  const { view } = status;

  return (
    <>
      <button
        ref={triggerRef}
        type="button"
        onClick={() => setOpen(true)}
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-label={t("health.open", { status: view.title })}
        className="flex h-11 items-center px-1"
      >
        <span className="inline-flex h-7 items-center gap-[7px] rounded-full border border-line bg-surface ps-[9px] pe-[11px] text-xs font-bold text-muted">
          <StatusDot tone={view.tone} halo pulse={view.state === "checking"} />
          {t("health.dev")}
        </span>
      </button>

      {open ? (
        <div className="fixed inset-0 z-50">
          <div className="animate-fade-in absolute inset-0 bg-scrim" onClick={close} aria-hidden="true" />
          <div
            ref={panelRef}
            role="dialog"
            aria-modal="true"
            aria-labelledby={titleId}
            className="animate-sheet-in absolute inset-x-0 bottom-0 max-h-[85dvh] overflow-y-auto rounded-t-[var(--radius-sheet)] border-t border-line bg-surface px-5 pt-2.5 shadow-pop pb-safe"
          >
            <span aria-hidden="true" className="mx-auto mb-3 block h-[5px] w-10 rounded-full bg-line-strong" />
            <button
              type="button"
              onClick={close}
              data-autofocus
              aria-label={t("health.close")}
              className="absolute end-2.5 top-3.5 grid size-11 place-items-center rounded-[var(--radius-control)] text-muted hover:bg-elevated"
            >
              <Icon name="close" size={20} strokeWidth={2} />
            </button>
            <div className="pb-4">
              <HealthPanel view={view} checking={status.checking} checkedAt={status.checkedAt} onRefresh={status.refresh} titleId={titleId} />
            </div>
          </div>
        </div>
      ) : null}
    </>
  );
}

/** Desktop: a row at the bottom of the sidebar that opens a popover above it. */
export function DevStatusSidebarChip() {
  const status = useDevStatus();
  const { open, setOpen, close, triggerRef, panelRef } = useDisclosure();
  const titleId = useId();
  const { t } = useInternationalization();

  useEffect(() => {
    if (!open) return;
    const onPointer = (event: PointerEvent) => {
      const target = event.target as Node;
      if (!panelRef.current?.contains(target) && !triggerRef.current?.contains(target)) setOpen(false);
    };
    document.addEventListener("pointerdown", onPointer);
    return () => document.removeEventListener("pointerdown", onPointer);
  }, [open, setOpen, panelRef, triggerRef]);

  if (!status) return null;
  const { view } = status;

  return (
    <div className="relative">
      {open ? (
        <div
          ref={panelRef}
          role="dialog"
          aria-labelledby={titleId}
          className="animate-fade-in absolute bottom-[calc(100%+10px)] start-0 z-40 w-80 rounded-[var(--radius-card)] border border-line bg-elevated p-4 shadow-pop"
        >
          <button
            type="button"
            onClick={close}
            data-autofocus
            aria-label={t("health.close")}
            className="absolute end-1.5 top-1.5 grid size-9 place-items-center rounded-xl text-muted hover:bg-surface"
          >
            <Icon name="close" size={18} strokeWidth={2} />
          </button>
          <HealthPanel view={view} checking={status.checking} checkedAt={status.checkedAt} onRefresh={status.refresh} titleId={titleId} compact />
        </div>
      ) : null}
      <button
        ref={triggerRef}
        type="button"
        onClick={() => setOpen((value) => !value)}
        aria-haspopup="dialog"
        aria-expanded={open}
        className="flex h-11 w-full items-center gap-2.5 rounded-[var(--radius-control)] border border-line bg-surface px-3 text-[13px] font-bold text-muted hover:border-line-strong"
      >
        <StatusDot tone={view.tone} halo pulse={view.state === "checking"} />
        <span className="min-w-0 flex-1 truncate text-start">{t("health.chip", { status: view.short })}</span>
        <Icon name="chevronUp" size={16} strokeWidth={2} className={open ? "rotate-180 transition-transform" : "transition-transform"} />
      </button>
    </div>
  );
}
