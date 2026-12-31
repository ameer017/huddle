"use client";

import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon, type IconName } from "@/components/ui/ui.icon";
import { Sheet } from "@/components/ui/ui.sheet";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import {
  isRoomApiError,
  type RoomParticipant,
} from "@/features/rooms/rooms.api";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";
import {
  REPORT_DETAILS_MAX,
  REPORT_REASONS,
  type ReportReason,
} from "./safety.api";
import {
  needsNote,
  useModeration,
  type ModerationAction,
} from "./safety.use-moderation";

/** What the room shows after an action: a short note under the header. */
export type SafetyNotice = { key: MessageKey; name: string };

type View =
  | { kind: "actions" }
  | { kind: "report" }
  | { kind: "sent"; blocked: boolean; blockFailed: boolean }
  | { kind: "confirm"; action: ModerationAction };

const reasonLabels: Record<ReportReason, MessageKey> = {
  harassment: "safety.reasonHarassment",
  hate: "safety.reasonHate",
  "sexual-content": "safety.reasonSexualContent",
  spam: "safety.reasonSpam",
  impersonation: "safety.reasonImpersonation",
  other: "safety.reasonOther",
};

const confirms: Record<
  ModerationAction,
  {
    title: MessageKey;
    body: MessageKey;
    note: MessageKey;
    yes: MessageKey;
    icon: IconName;
    danger: boolean;
    done: MessageKey;
  }
> = {
  block: {
    title: "safety.blockTitle",
    body: "safety.blockBody",
    note: "safety.noUndo",
    yes: "safety.block",
    icon: "block",
    danger: true,
    done: "safety.toastBlocked",
  },
  mute: {
    title: "safety.muteTitle",
    body: "safety.muteBody",
    note: "safety.noUndo",
    yes: "safety.muteForMe",
    icon: "mute",
    danger: false,
    done: "safety.toastMuted",
  },
  remove: {
    title: "safety.removeTitle",
    body: "safety.removeBody",
    note: "safety.hostOnly",
    yes: "safety.remove",
    icon: "userMinus",
    danger: true,
    done: "safety.toastRemoved",
  },
  hostMute: {
    title: "safety.hostMuteTitle",
    body: "safety.hostMuteBody",
    note: "safety.hostOnly",
    yes: "safety.hostMute",
    icon: "micOff",
    danger: false,
    done: "safety.toastHostMuted",
  },
};

function errorKey(error: unknown): MessageKey {
  if (isRoomApiError(error, "rateLimited")) return "safety.tooMany";
  if (isRoomApiError(error, "notFound")) return "safety.goneAlready";
  if (isRoomApiError(error, "forbidden")) return "safety.notAllowed";
  return "safety.failed";
}

function ActionRow({
  icon,
  label,
  hint,
  danger,
  onClick,
}: {
  icon: IconName;
  label: string;
  hint: string;
  danger?: boolean;
  onClick: () => void;
}) {
  return (
    <li className="border-t border-line first:border-t-0">
      <button
        type="button"
        onClick={onClick}
        className="flex min-h-16 w-full items-center gap-3 px-3.5 py-2.5 text-start hover:bg-elevated focus-visible:bg-elevated"
      >
        <span
          aria-hidden="true"
          className={cx(
            "grid size-9.5 shrink-0 place-items-center rounded-xl",
            danger ? "bg-danger-soft text-danger-fg" : "bg-elevated text-fg",
          )}
        >
          <Icon name={icon} size={19} strokeWidth={2.2} />
        </span>
        <span className="flex min-w-0 flex-1 flex-col gap-0.5">
          <span
            className={cx(
              "text-[15px] font-extrabold",
              danger ? "text-danger-fg" : "text-fg",
            )}
          >
            {label}
          </span>
          <span className="text-[13px] font-semibold leading-snug text-muted">
            {hint}
          </span>
        </span>
      </button>
    </li>
  );
}

function BackButton({ onClick }: { onClick: () => void }) {
  const { t } = useInternationalization();
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={t("safety.back")}
      className="-ms-2.5 grid size-11 shrink-0 place-items-center rounded-xl text-fg hover:bg-elevated"
    >
      <Icon
        name="back"
        size={20}
        strokeWidth={2.2}
        className="rtl:-scale-x-100"
      />
    </button>
  );
}

function ErrorNote({ children }: { children: ReactNode }) {
  return (
    <p
      role="alert"
      className="flex gap-2.5 rounded-card bg-warn-soft px-3.5 py-3 text-sm font-bold leading-snug text-warn-fg"
    >
      <Icon
        name="clock"
        size={18}
        strokeWidth={2.4}
        className="mt-px shrink-0"
      />
      <span>{children}</span>
    </p>
  );
}

/**
 * Someone in the room: mute, block or report them, and for the host of a normal room, mute them for everyone or remove them.
 * Every action that can't be undone asks first. Reports never tell the other person who sent them.
 */
export function PersonSheet({
  person,
  roomPublicId,
  roomTitle,
  isHost,
  present,
  onClose,
  onDone,
}: {
  person: RoomParticipant | null;
  roomPublicId: string;
  roomTitle: string;
  /** The host of a normal room. Matched rooms have no host. */
  isHost: boolean;
  present: boolean;
  onClose: () => void;
  onDone: (notice: SafetyNotice) => void;
}) {
  const { t, format } = useInternationalization();
  const titleId = useId();
  const bodyId = useId();
  const detailsId = useId();
  const noteHintId = useId();
  const [view, setView] = useState<View>({ kind: "actions" });
  const [reason, setReason] = useState<ReportReason | null>(null);
  const [details, setDetails] = useState("");
  const [alsoBlock, setAlsoBlock] = useState(false);
  const { act, report } = useModeration(roomPublicId, person?.publicId ?? null);
  const body = useRef<HTMLDivElement>(null);

  // Each step of the sheet moves focus to its own starting point, so keyboard and screen-reader users follow along.
  // A retried block that goes through counts as a new step too, since its button goes away.
  const step =
    view.kind === "sent" && !view.blockFailed ? "sent-done" : view.kind;
  useEffect(() => {
    body.current?.querySelector<HTMLElement>("[data-autofocus]")?.focus();
  }, [step]);

  const name = person?.nickname ?? "";

  const reset = () => {
    setView({ kind: "actions" });
    setReason(null);
    setDetails("");
    setAlsoBlock(false);
    act.reset();
    report.reset();
  };
  const close = () => {
    reset();
    onClose();
  };
  const go = (next: View) => {
    act.reset();
    report.reset();
    setView(next);
  };

  const confirm = view.kind === "confirm" ? confirms[view.action] : null;
  const noteRequired = reason === "other";
  const missingNote = needsNote(reason, details);
  const canSend = reason !== null && !missingNote;

  return (
    <Sheet
      open={person !== null}
      onClose={close}
      labelledBy={titleId}
      describedBy={confirm ? bodyId : undefined}
      role={confirm ? "alertdialog" : "dialog"}
    >
      {person ? (
        <div ref={body} className="flex flex-col gap-4 pb-4 md:pb-0">
          {view.kind === "actions" ? (
            <>
              <div className="flex items-center gap-3.5">
                <GuestAvatar
                  avatarId={person.avatarId}
                  nickname={person.nickname}
                  size={56}
                  decorative
                />
                <div className="min-w-0 flex-1">
                  <h2
                    id={titleId}
                    className="truncate text-xl font-extrabold tracking-[-0.015em] text-fg"
                  >
                    {name}
                  </h2>
                  <p className="text-sm font-semibold text-muted">
                    {t(present ? "safety.here" : "rooms.room.away")} {"·"}{" "}
                    {t("safety.personIn", { room: roomTitle })}
                  </p>
                </div>
              </div>
              <ul
                aria-label={t("safety.forYou")}
                className="overflow-hidden rounded-card border border-line bg-bg"
              >
                <ActionRow
                  icon="mute"
                  label={t("safety.muteForMe")}
                  hint={t("safety.muteForMeHint")}
                  onClick={() => go({ kind: "confirm", action: "mute" })}
                />
                <ActionRow
                  icon="block"
                  label={t("safety.block")}
                  hint={t("safety.blockHint")}
                  danger
                  onClick={() => go({ kind: "confirm", action: "block" })}
                />
                <ActionRow
                  icon="flag"
                  label={t("safety.report")}
                  hint={t("safety.reportHint")}
                  danger
                  onClick={() => go({ kind: "report" })}
                />
              </ul>
              {isHost ? (
                <>
                  <p className="-mb-2 text-[12px] font-extrabold uppercase tracking-[0.06em] text-muted">
                    {t("safety.hostTools")}
                  </p>
                  <ul
                    aria-label={t("safety.hostTools")}
                    className="overflow-hidden rounded-card border border-line bg-bg"
                  >
                    <ActionRow
                      icon="micOff"
                      label={t("safety.hostMute")}
                      hint={t("safety.hostMuteHint")}
                      onClick={() =>
                        go({ kind: "confirm", action: "hostMute" })
                      }
                    />
                    <ActionRow
                      icon="userMinus"
                      label={t("safety.remove")}
                      hint={t("safety.removeHint")}
                      danger
                      onClick={() => go({ kind: "confirm", action: "remove" })}
                    />
                  </ul>
                </>
              ) : null}
              <p className="flex gap-2 text-[13px] font-semibold leading-relaxed text-muted">
                <Icon
                  name="info"
                  size={15}
                  strokeWidth={2.2}
                  className="mt-0.5 shrink-0"
                />
                <span>{t("safety.accountNote", { name })}</span>
              </p>
              <Button
                variant="secondary"
                size="lg"
                onClick={close}
                data-autofocus
              >
                {t("rooms.room.close")}
              </Button>
            </>
          ) : null}

          {view.kind === "confirm" && confirm ? (
            <>
              <div className="flex flex-col items-center gap-2.5 pt-2 text-center">
                <span className="relative">
                  <GuestAvatar
                    avatarId={person.avatarId}
                    nickname={person.nickname}
                    size={64}
                    decorative
                  />
                  <span
                    aria-hidden="true"
                    className={cx(
                      "absolute -bottom-1.5 -inset-e-1.5 grid size-7.5 place-items-center rounded-full ring-3 ring-surface",
                      confirm.danger
                        ? "bg-danger-soft text-danger-fg"
                        : "bg-warn-soft text-warn-fg",
                    )}
                  >
                    <Icon name={confirm.icon} size={16} strokeWidth={2.4} />
                  </span>
                </span>
                <h2
                  id={titleId}
                  className="mt-2 text-[22px] font-extrabold tracking-[-0.02em] text-fg"
                >
                  {t(confirm.title, { name })}
                </h2>
                <p
                  id={bodyId}
                  className="text-[15px] leading-relaxed text-muted"
                >
                  {t(confirm.body, { name, room: roomTitle })}
                </p>
                <p className="rounded-full bg-elevated px-2.5 py-1 text-[12px] font-extrabold text-muted">
                  {t(confirm.note)}
                </p>
              </div>
              {act.isError ? (
                <ErrorNote>{t(errorKey(act.error), { name })}</ErrorNote>
              ) : null}
              <div className="flex flex-col gap-2.5">
                <Button
                  variant={confirm.danger ? "danger" : "primary"}
                  size="lg"
                  loading={act.isPending}
                  onClick={() =>
                    act.mutate(view.action, {
                      onSuccess: () => {
                        onDone({ key: confirm.done, name });
                        close();
                      },
                    })
                  }
                >
                  {t(confirm.yes)}
                </Button>
                <Button
                  variant="secondary"
                  size="lg"
                  onClick={() => go({ kind: "actions" })}
                  data-autofocus
                >
                  {t("safety.cancel")}
                </Button>
              </div>
            </>
          ) : null}

          {view.kind === "report" ? (
            <form
              className="flex flex-col gap-4"
              onSubmit={(event) => {
                event.preventDefault();
                if (!reason || missingNote || report.isPending) return;
                report.mutate(
                  { reason, details, alsoBlock },
                  {
                    onSuccess: ({ blocked, blockFailed }) =>
                      setView({ kind: "sent", blocked, blockFailed }),
                  },
                );
              }}
            >
              <div className="flex items-center gap-2">
                <BackButton onClick={() => go({ kind: "actions" })} />
                <div className="min-w-0 flex-1">
                  <h2
                    id={titleId}
                    tabIndex={-1}
                    data-autofocus
                    className="truncate text-xl font-extrabold tracking-[-0.015em] text-fg outline-none"
                  >
                    {t("safety.reportTitle", { name })}
                  </h2>
                  <p className="text-[13px] font-semibold text-muted">
                    {t("safety.reportAnonymous")}
                  </p>
                </div>
                <GuestAvatar
                  avatarId={person.avatarId}
                  nickname={person.nickname}
                  size={36}
                  decorative
                />
              </div>
              {report.isError ? (
                <ErrorNote>{t(errorKey(report.error), { name })}</ErrorNote>
              ) : null}
              <fieldset className="flex flex-col gap-2">
                <legend className="pb-2 text-[15px] font-extrabold text-fg">
                  {t("safety.reasonLegend")}
                </legend>
                <div className="grid grid-cols-2 gap-2">
                  {REPORT_REASONS.map((key) => {
                    const on = reason === key;
                    return (
                      <label
                        key={key}
                        className={cx(
                          "flex min-h-13 cursor-pointer items-center gap-2 rounded-control border px-3 py-2 text-sm font-extrabold leading-tight text-fg has-focus-visible:outline-2 has-focus-visible:outline-accent",
                          on
                            ? "border-2 border-accent bg-accent-soft"
                            : "border-line bg-bg hover:border-line-strong",
                        )}
                      >
                        <input
                          type="radio"
                          name="reason"
                          value={key}
                          checked={on}
                          onChange={() => setReason(key)}
                          className="size-4.5 shrink-0 accent-(--color-accent)"
                        />
                        {t(reasonLabels[key])}
                      </label>
                    );
                  })}
                </div>
              </fieldset>
              <div className="flex flex-col gap-1.5">
                <label
                  htmlFor={detailsId}
                  className="text-sm font-extrabold text-fg"
                >
                  {t("safety.detailsLabel")}{" "}
                  <span className="font-semibold text-muted">
                    {t(noteRequired ? "safety.required" : "safety.optional")}
                  </span>
                </label>
                {noteRequired ? (
                  <p
                    id={noteHintId}
                    className="text-[13px] font-semibold leading-snug text-muted"
                  >
                    {t("safety.otherNeedsNote")}
                  </p>
                ) : null}
                <textarea
                  id={detailsId}
                  rows={3}
                  required={noteRequired}
                  aria-required={noteRequired}
                  aria-describedby={noteRequired ? noteHintId : undefined}
                  value={details}
                  maxLength={REPORT_DETAILS_MAX}
                  placeholder={t("safety.detailsPlaceholder")}
                  onChange={(event) => setDetails(event.target.value)}
                  className="resize-none rounded-control border border-line bg-bg px-3.5 py-3 text-[15px] leading-snug text-fg outline-none placeholder:text-faint focus:border-accent"
                />
                <span className="self-end text-[12px] font-bold tabular-nums text-muted">{`${format.number(details.length)}/${format.number(REPORT_DETAILS_MAX)}`}</span>
              </div>
              <label className="flex min-h-12 cursor-pointer items-center gap-3 text-[15px] font-bold text-fg">
                <input
                  type="checkbox"
                  checked={alsoBlock}
                  onChange={(event) => setAlsoBlock(event.target.checked)}
                  className="size-5 shrink-0 accent-(--color-accent)"
                />
                {t("safety.alsoBlock", { name })}
              </label>
              <Button
                type="submit"
                variant={canSend ? "danger" : "secondary"}
                size="lg"
                unavailable={!canSend}
                loading={report.isPending}
              >
                {t(
                  !reason
                    ? "safety.pickReason"
                    : missingNote
                      ? "safety.addNote"
                      : "safety.sendReport",
                )}
              </Button>
            </form>
          ) : null}

          {view.kind === "sent" ? (
            <>
              <div
                role="status"
                className="flex flex-col items-center gap-2.5 px-1 pt-3 text-center"
              >
                <span
                  aria-hidden="true"
                  className="grid size-18 place-items-center rounded-full bg-ok-soft text-ok-fg"
                >
                  <Icon name="check" size={34} strokeWidth={2.6} />
                </span>
                <h2
                  id={titleId}
                  className="mt-1.5 text-[22px] font-extrabold tracking-[-0.02em] text-fg"
                >
                  {t("safety.sentTitle")}
                </h2>
                <p className="text-[15px] leading-relaxed text-muted">
                  {t(
                    view.blocked ? "safety.sentBodyBlocked" : "safety.sentBody",
                    { name },
                  )}
                </p>
              </div>
              {view.blockFailed ? (
                <>
                  <ErrorNote>
                    {t(
                      act.isError
                        ? errorKey(act.error)
                        : "safety.blockDidntGoThrough",
                      { name },
                    )}
                  </ErrorNote>
                  <Button
                    variant="danger"
                    size="lg"
                    loading={act.isPending}
                    onClick={() =>
                      act.mutate("block", {
                        onSuccess: () =>
                          setView({
                            kind: "sent",
                            blocked: true,
                            blockFailed: false,
                          }),
                      })
                    }
                  >
                    {t("safety.retryBlock", { name })}
                  </Button>
                </>
              ) : null}
              <Button
                variant={view.blockFailed ? "secondary" : "primary"}
                size="lg"
                data-autofocus
                onClick={() => {
                  onDone({
                    key: view.blocked
                      ? "safety.toastBlocked"
                      : "safety.toastReported",
                    name,
                  });
                  close();
                }}
              >
                {t("safety.backToRoom")}
              </Button>
            </>
          ) : null}
        </div>
      ) : null}
    </Sheet>
  );
}
