"use client";

import { useCallback, useId, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { Sheet } from "@/components/ui/ui.sheet";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useGuestSession } from "@/features/guest/guest.use-session";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";
import { isRoomApiError, ROOM_CAPACITY_MAX, ROOM_CAPACITY_MIN, ROOM_DEFAULT_CAPACITY, ROOM_TITLE_MAX, type CreatedRoom } from "./rooms.api";
import { useCreateRoom } from "./rooms.use-rooms";

const nameKeys = ["n1", "n2", "n3", "n4", "n5", "n6", "n7", "n8"] as const;

type Kind = "public" | "private";

/** "Start a room": a name (or a random one), public or private, and how many seats. */
export function CreateRoomSheet({ open, onClose, onCreated }: { open: boolean; onClose: () => void; onCreated: (room: CreatedRoom) => void }) {
  const { t, format } = useInternationalization();
  const { data: guest } = useGuestSession();
  const create = useCreateRoom();
  const titleId = useId();
  const nameId = useId();
  const errorId = useId();
  const [name, setName] = useState("");
  const [kind, setKind] = useState<Kind>("public");
  const [capacity, setCapacity] = useState<number>(ROOM_DEFAULT_CAPACITY.public);
  const [touched, setTouched] = useState(false);

  const { reset } = create;
  const close = useCallback(() => {
    reset();
    setTouched(false);
    onClose();
  }, [reset, onClose]);

  const pickKind = (next: Kind) => {
    setKind(next);
    setCapacity(ROOM_DEFAULT_CAPACITY[next]);
  };

  const randomName = () => {
    const others = nameKeys.filter((key) => t(`rooms.names.${key}` as MessageKey) !== name);
    const key = others[Math.floor(Math.random() * others.length)] ?? "n1";
    setName(t(`rooms.names.${key}` as MessageKey));
  };

  const trimmed = name.trim();
  const nameMissing = touched && trimmed === "";

  const submit = (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (!trimmed || create.isPending) return;
    create.mutate({ title: trimmed, type: kind, capacity }, { onSuccess: (room) => onCreated(room) });
  };

  const error = create.isError ? (isRoomApiError(create.error, "rateLimited") ? t("rooms.create.rateLimited") : t("rooms.create.error")) : null;

  return (
    <Sheet open={open} onClose={close} labelledBy={titleId}>
      <form onSubmit={submit} noValidate className="flex flex-col gap-5 pb-4 md:pb-0">
        <div>
          <h2 id={titleId} className="text-xl font-extrabold tracking-[-0.015em] text-fg">
            {t("rooms.create.title")}
          </h2>
          <p className="mt-1 text-sm text-muted">{t("rooms.create.description")}</p>
        </div>

        <div className="flex flex-col gap-1.5">
          <div className="flex items-baseline justify-between">
            <label htmlFor={nameId} className="text-sm font-bold text-fg">
              {t("rooms.create.name")}
            </label>
            <span aria-hidden="true" className="text-xs tabular-nums text-muted">
              {`${format.number(name.length)}/${format.number(ROOM_TITLE_MAX)}`}
            </span>
          </div>
          <div className="flex gap-2">
            <input
              id={nameId}
              value={name}
              onChange={(event) => setName(event.target.value)}
              onBlur={() => setTouched(true)}
              maxLength={ROOM_TITLE_MAX}
              autoComplete="off"
              data-autofocus
              aria-invalid={nameMissing || undefined}
              aria-describedby={nameMissing ? errorId : undefined}
              className={cx(
                "h-12 min-w-0 flex-1 rounded-[var(--radius-control)] border bg-bg px-3.5 text-[15px] font-semibold text-fg outline-none focus:border-accent",
                nameMissing ? "border-danger" : "border-line",
              )}
            />
            <button
              type="button"
              onClick={randomName}
              aria-label={t("rooms.create.random")}
              title={t("rooms.create.random")}
              className="grid size-12 shrink-0 place-items-center rounded-[var(--radius-control)] border border-line bg-elevated text-accent transition-transform hover:border-line-strong active:rotate-12"
            >
              <Icon name="shuffle" size={20} strokeWidth={2} />
            </button>
          </div>
          {nameMissing ? (
            <p id={errorId} className="text-[13px] font-semibold text-danger-fg">
              {t("rooms.create.nameRequired")}
            </p>
          ) : null}
        </div>

        <fieldset className="flex flex-col gap-2">
          <legend className="mb-2 text-sm font-bold text-fg">{t("rooms.create.who")}</legend>
          <div className="grid grid-cols-2 gap-2.5">
            {(["public", "private"] as const).map((option) => (
              <label
                key={option}
                className={cx(
                  "flex cursor-pointer flex-col gap-1 rounded-[var(--radius-card)] border-[1.5px] p-3 transition-colors has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-accent",
                  kind === option ? "border-accent bg-accent-soft" : "border-line bg-surface hover:border-line-strong",
                )}
              >
                <input type="radio" name="room-kind" value={option} checked={kind === option} onChange={() => pickKind(option)} className="sr-only" />
                <span className="flex items-center gap-1.5 text-[15px] font-extrabold text-fg">
                  <Icon name={option === "public" ? "door" : "lock"} size={17} strokeWidth={2} />
                  {t(option === "public" ? "rooms.public" : "rooms.private")}
                </span>
                <span className="text-[13px] leading-snug text-muted">{t(option === "public" ? "rooms.create.publicDescription" : "rooms.create.privateDescription")}</span>
              </label>
            ))}
          </div>
        </fieldset>

        <div className="flex flex-col gap-2.5">
          <div className="flex items-center justify-between">
            <span id={`${nameId}-seats`} className="text-sm font-bold text-fg">
              {t("rooms.create.seats")}
            </span>
            <div role="group" aria-labelledby={`${nameId}-seats`} className="flex items-center gap-1">
              <button
                type="button"
                onClick={() => setCapacity((value) => Math.max(ROOM_CAPACITY_MIN, value - 1))}
                disabled={capacity <= ROOM_CAPACITY_MIN}
                aria-label={t("rooms.create.fewer")}
                className="grid size-10 place-items-center rounded-full border border-line bg-elevated text-fg disabled:opacity-40"
              >
                <Icon name="minus" size={18} strokeWidth={2.2} />
              </button>
              <output aria-live="polite" className="w-9 text-center text-lg font-extrabold tabular-nums text-fg">
                {format.number(capacity)}
              </output>
              <button
                type="button"
                onClick={() => setCapacity((value) => Math.min(ROOM_CAPACITY_MAX, value + 1))}
                disabled={capacity >= ROOM_CAPACITY_MAX}
                aria-label={t("rooms.create.more")}
                className="grid size-10 place-items-center rounded-full border border-line bg-elevated text-fg disabled:opacity-40"
              >
                <Icon name="plus" size={18} strokeWidth={2.2} />
              </button>
            </div>
          </div>
          <div aria-hidden="true" className="flex flex-wrap items-center gap-1.5 rounded-[var(--radius-card)] bg-elevated p-2.5">
            <GuestAvatar avatarId={guest?.avatarId} nickname={guest?.nickname} size={28} decorative />
            {Array.from({ length: capacity - 1 }, (_, index) => (
              <span key={index} className="size-7 rounded-full border-[1.5px] border-dashed border-line-strong" />
            ))}
          </div>
          <p className="text-[13px] text-muted">{t("rooms.create.seatsNote")}</p>
        </div>

        {error ? (
          <p role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg">
            {error}
          </p>
        ) : null}

        <div className="flex flex-col gap-2.5 md:flex-row-reverse">
          <Button type="submit" size="lg" loading={create.isPending} className="md:flex-1">
            {t(kind === "public" ? "rooms.create.openPublic" : "rooms.create.openPrivate")}
          </Button>
          <Button variant="secondary" size="lg" onClick={close} className="md:flex-1">
            {t("rooms.create.cancel")}
          </Button>
        </div>
      </form>
    </Sheet>
  );
}
