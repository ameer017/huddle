"use client";

import { useEffect, useId, useRef, useState, type FormEvent, type KeyboardEvent } from "react";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { MESSAGE_MAX, type RoomErrorKind } from "./rooms.api";

/** The counter shows once a message gets long. */
const COUNTER_FROM = 400;

type ComposerProps = {
  /** Paused while reconnecting: typing is kept, sending waits. */
  paused: boolean;
  /** Why sending is held, shown above the box (Trivia answering, so nobody gives the answer away). */
  heldNote?: string | null;
  onSend: (body: string) => Promise<RoomErrorKind | null>;
  onTyping: () => void;
  onStopTyping: () => void;
  /** Lets an icebreaker drop text straight in. */
  draft?: string;
  onDraftChange?: (value: string) => void;
};

/** The message box, fixed above the phone's safe area. Enter sends, Shift+Enter adds a line. */
export function RoomComposer({ paused, heldNote = null, onSend, onTyping, onStopTyping, draft, onDraftChange }: ComposerProps) {
  const { t, format } = useInternationalization();
  const [ownDraft, setOwnDraft] = useState("");
  const value = draft ?? ownDraft;
  const setValue = onDraftChange ?? setOwnDraft;
  const valueRef = useRef(value);
  useEffect(() => {
    valueRef.current = value;
  }, [value]);
  const [error, setError] = useState<RoomErrorKind | null>(null);
  const inputId = useId();
  const errorId = useId();
  const noteId = useId();
  const held = Boolean(heldNote);
  const canSend = !paused && !held && value.trim().length > 0 && value.length <= MESSAGE_MAX;

  const submit = async (event?: FormEvent) => {
    event?.preventDefault();
    if (!canSend) return;
    const text = value;
    setError(null);
    onStopTyping();
    // Clear straight away so the next line can be typed while this one is in flight.
    setValue("");
    const failure = await onSend(text);
    if (!failure) return;
    setError(failure);
    if (!valueRef.current.trim()) setValue(text);
  };

  const onKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing) {
      event.preventDefault();
      void submit();
    }
  };

  return (
    <form onSubmit={(event) => void submit(event)} className="border-t border-line bg-bg px-3 pt-2.5 pb-safe md:px-6 md:pb-4">
      {error ? (
        <p id={errorId} role="alert" className="mb-2 px-1 text-[13px] font-semibold text-danger-fg">
          {t(error === "rateLimited" ? "rooms.room.slowDown" : "rooms.room.sendFailed")}
        </p>
      ) : null}
      {heldNote ? (
        <p id={noteId} role="status" className="mb-2 px-1 text-[13px] font-semibold text-muted">
          {heldNote}
        </p>
      ) : null}
      <div className="flex items-end gap-2">
        <label htmlFor={inputId} className="sr-only">
          {t("rooms.room.message")}
        </label>
        <textarea
          id={inputId}
          rows={1}
          value={value}
          maxLength={MESSAGE_MAX}
          placeholder={t("rooms.room.messagePlaceholder")}
          aria-describedby={[error ? errorId : null, held ? noteId : null].filter(Boolean).join(" ") || undefined}
          onChange={(event) => {
            setValue(event.target.value);
            if (event.target.value.trim() && !held) onTyping();
            else onStopTyping();
          }}
          onBlur={onStopTyping}
          onKeyDown={onKeyDown}
          className="max-h-32 min-h-12 flex-1 resize-none rounded-feature border border-line bg-surface px-4 py-3 text-[15px] leading-snug text-fg outline-none field-sizing:content placeholder:text-faint focus:border-accent"
        />
        <button
          type="submit"
          aria-label={t("rooms.room.send")}
          aria-disabled={!canSend || undefined}
          className={cx(
            "grid size-12 shrink-0 place-items-center rounded-full transition-[background-color,transform] active:scale-95",
            canSend ? "bg-accent-fill text-on-accent hover:bg-accent-fill-hover" : "cursor-not-allowed bg-elevated text-faint",
          )}
        >
          <Icon name="send" size={20} strokeWidth={2} className="rtl:-scale-x-100" />
        </button>
      </div>
      {value.length >= COUNTER_FROM ? (
        <p aria-live="polite" className={cx("mt-1 px-2 text-end text-[12px] tabular-nums", value.length >= MESSAGE_MAX ? "text-danger-fg" : "text-muted")}>
          {`${format.number(value.length)}/${format.number(MESSAGE_MAX)}`}
        </p>
      ) : null}
    </form>
  );
}
