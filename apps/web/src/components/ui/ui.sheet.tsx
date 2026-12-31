"use client";

import { useEffect, useRef, type ReactNode } from "react";
import { cx } from "@/lib/lib.cx";

type SheetProps = {
  open: boolean;
  onClose: () => void;
  /** id of the sheet's heading. */
  labelledBy: string;
  describedBy?: string;
  /** alertdialog for questions that need an answer, like "close it for everyone?" */
  role?: "dialog" | "alertdialog";
  className?: string;
  children: ReactNode;
};

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), textarea:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])';

/**
 * A bottom sheet on phones and a centred dialog on wider screens.
 * Escape and the backdrop close it; Tab stays inside it; focus moves to the element marked data-autofocus, and back to where it was on close.
 */
export function Sheet({ open, onClose, labelledBy, describedBy, role = "dialog", className, children }: SheetProps) {
  const panel = useRef<HTMLDivElement>(null);
  // Read through a ref so a new onClose on each render doesn't re-run the focus effect and pull focus out of a field.
  const closeRef = useRef(onClose);
  useEffect(() => {
    closeRef.current = onClose;
  }, [onClose]);

  useEffect(() => {
    if (!open) return;
    const previous = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    const target = panel.current?.querySelector<HTMLElement>("[data-autofocus]") ?? panel.current;
    target?.focus();
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        closeRef.current();
        return;
      }
      if (event.key !== "Tab" || !panel.current) return;
      // Keep Tab inside the sheet: from the last control back to the first, and the other way with Shift.
      const focusable = Array.from(panel.current.querySelectorAll<HTMLElement>(FOCUSABLE)).filter((element) => !element.closest("[hidden], [inert]"));
      const first = focusable[0];
      const last = focusable[focusable.length - 1];
      const current = document.activeElement;
      if (!first || !last) {
        event.preventDefault();
        panel.current.focus();
      } else if (event.shiftKey && (current === first || current === panel.current)) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && current === last) {
        event.preventDefault();
        first.focus();
      } else if (!panel.current.contains(current)) {
        event.preventDefault();
        first.focus();
      }
    };
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("keydown", onKey);
      previous?.focus();
    };
  }, [open]);

  if (!open) return null;
  return (
    <div className="fixed inset-0 z-50 md:grid md:place-items-center md:p-6">
      <div className="animate-fade-in absolute inset-0 bg-scrim" onClick={onClose} aria-hidden="true" />
      <div
        ref={panel}
        role={role}
        aria-modal="true"
        aria-labelledby={labelledBy}
        aria-describedby={describedBy}
        tabIndex={-1}
        className={cx(
          "animate-sheet-in absolute inset-x-0 bottom-0 flex max-h-[92dvh] flex-col gap-[18px] overflow-y-auto rounded-t-[var(--radius-sheet)] border-t border-line bg-surface px-5 pt-2.5 shadow-pop pb-safe outline-none",
          "md:relative md:max-w-md md:rounded-[var(--radius-sheet)] md:border md:p-6",
          className,
        )}
      >
        <span aria-hidden="true" className="mx-auto block h-[5px] w-10 shrink-0 rounded-full bg-line-strong md:hidden" />
        {children}
      </div>
    </div>
  );
}
