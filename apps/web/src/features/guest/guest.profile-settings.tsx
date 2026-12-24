"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useId, useRef, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/ui.button";
import { Card } from "@/components/ui/ui.card";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { isGuestApiError, type GuestProfile } from "./guest.api";
import { GuestAvatar } from "./guest.avatar";
import { isAvatarId, type AvatarId } from "./guest.avatars";
import { AvatarPicker, NicknameField } from "./guest.identity-fields";
import { isValidNickname, randomNickname } from "./guest.nickname";
import { useEndGuestSession, useGuestSession, useSaveGuestProfile } from "./guest.use-session";

/** Profile: the guest card, then nickname and avatar with a Save button that only wakes up once something changed. */
export function GuestIdentitySettings() {
  const { data: guest } = useGuestSession();
  // The page sits behind the guest gate, so a guest is always here.
  if (!guest) return null;
  return <IdentityForm guest={guest} />;
}

function IdentityForm({ guest }: { guest: GuestProfile }) {
  const { t } = useInternationalization();
  const router = useRouter();
  const save = useSaveGuestProfile();
  const savedName = guest.nickname ?? "";
  const savedAvatar: AvatarId = isAvatarId(guest.avatarId) ? guest.avatarId : "fox";
  const [nickname, setNickname] = useState(savedName);
  const [avatar, setAvatar] = useState<AvatarId>(savedAvatar);
  const [tried, setTried] = useState(false);

  const changed = nickname.trim() !== savedName || avatar !== savedAvatar || !isAvatarId(guest.avatarId);
  const canSave = changed && isValidNickname(nickname);
  const randomName = useCallback(() => setNickname((current) => randomNickname(Math.random, current)), []);

  const { mutate, isPending } = save;
  const submit = useCallback(
    (event: FormEvent) => {
      event.preventDefault();
      setTried(true);
      if (!canSave || isPending) return;
      mutate({ nickname: nickname.trim(), avatarId: avatar });
    },
    [canSave, isPending, mutate, nickname, avatar],
  );

  const ageRequired = isGuestApiError(save.error, "forbidden");
  const saveFailed = save.isError && !isGuestApiError(save.error, "unauthorized") && !ageRequired;

  useEffect(() => {
    if (ageRequired) router.replace("/");
  }, [ageRequired, router]);

  return (
    <>
      <Card as="section" aria-labelledby="guest-card" className="flex items-center gap-4 p-4">
        <GuestAvatar avatarId={guest.avatarId} nickname={guest.nickname} size={72} decorative />
        <div className="min-w-0">
          <h2 id="guest-card" className="truncate text-[21px] font-extrabold tracking-[-0.015em] text-fg">
            {guest.nickname}
          </h2>
          <p className="mt-0.5 inline-flex items-center gap-1.5 text-[13px] font-semibold text-muted">
            <Icon name="lock" size={14} strokeWidth={2} />
            {t("guest.profile.onDevice")}
          </p>
        </div>
      </Card>

      <section aria-labelledby="your-guest" className="flex flex-col gap-4">
        <h2 id="your-guest" className="text-lg font-extrabold text-fg">
          {t("guest.profile.title")}
        </h2>
        <form onSubmit={submit} noValidate className="flex flex-col gap-4">
          <NicknameField value={nickname} onChange={setNickname} onRandom={randomName} showError={tried} />
          <div className="flex flex-col gap-2">
            <span id="profile-avatar" className="text-sm font-bold text-fg">
              {t("guest.fields.avatar")}
            </span>
            <AvatarPicker value={avatar} onChange={setAvatar} layout="row" labelledBy="profile-avatar" />
          </div>
          {ageRequired ? (
            <p role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg">
              {t("guest.fields.ageRequired")}
            </p>
          ) : null}
          {saveFailed ? (
            <p role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg">
              {isGuestApiError(save.error, "invalid") ? t("guest.fields.nicknameError") : t("guest.profile.saveError")}
            </p>
          ) : null}
          <div className="flex items-center gap-3">
            <Button type="submit" size="lg" variant={canSave || isPending ? "primary" : "secondary"} loading={isPending} unavailable={!canSave && !isPending}>
              {t("guest.profile.save")}
            </Button>
            {save.isSuccess && !changed ? (
              <span role="status" className="inline-flex items-center gap-1.5 text-sm font-bold text-ok-fg">
                <Icon name="check" size={16} strokeWidth={2.8} />
                {t("guest.profile.saved")}
              </span>
            ) : null}
          </div>
        </form>
      </section>
    </>
  );
}

/** Privacy note and "End session", with a confirm sheet because it can't be undone. */
export function GuestSessionSettings() {
  const { data: guest } = useGuestSession();
  const { t } = useInternationalization();
  const end = useEndGuestSession();
  const [open, setOpen] = useState(false);
  const trigger = useRef<HTMLButtonElement>(null);
  const sheet = useRef<HTMLDivElement>(null);
  const titleId = useId();
  const bodyId = useId();

  const { reset } = end;
  const close = useCallback(() => {
    setOpen(false);
    reset();
    trigger.current?.focus();
  }, [reset]);

  useEffect(() => {
    if (!open) return;
    sheet.current?.querySelector<HTMLElement>("[data-autofocus]")?.focus();
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") close();
    };
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [open, close]);

  return (
    <Card as="section" aria-labelledby="privacy" className="flex flex-col gap-4 p-[18px] md:p-[22px]">
      <div>
        <h2 id="privacy" className="text-lg font-extrabold text-fg">
          {t("guest.profile.privacy")}
        </h2>
        <p className="mt-1.5 text-sm leading-relaxed text-muted">{t("guest.profile.privacyBody")}</p>
      </div>
      <Button ref={trigger} variant="danger-outline" size="lg" onClick={() => setOpen(true)} aria-haspopup="dialog" className="self-start">
        <Icon name="logout" size={18} strokeWidth={2} />
        {t("guest.profile.end")}
      </Button>

      {open ? (
        <div className="fixed inset-0 z-50 md:grid md:place-items-center md:p-6">
          <div className="animate-fade-in absolute inset-0 bg-scrim" onClick={close} aria-hidden="true" />
          <div
            ref={sheet}
            role="alertdialog"
            aria-modal="true"
            aria-labelledby={titleId}
            aria-describedby={bodyId}
            className="animate-sheet-in absolute inset-x-0 bottom-0 flex flex-col gap-[18px] rounded-t-[var(--radius-sheet)] border-t border-line bg-surface px-5 pt-2.5 shadow-pop pb-safe md:relative md:max-w-md md:rounded-[var(--radius-sheet)] md:border md:p-6"
          >
            <span aria-hidden="true" className="mx-auto block h-[5px] w-10 rounded-full bg-line-strong md:hidden" />
            <div className="flex items-center gap-3.5">
              <GuestAvatar avatarId={guest?.avatarId} nickname={guest?.nickname} size={52} decorative />
              <h2 id={titleId} className="text-xl font-extrabold leading-tight tracking-[-0.015em] text-fg">
                {t("guest.profile.endTitle")}
              </h2>
            </div>
            <p id={bodyId} className="text-[15px] leading-relaxed text-muted">
              {t("guest.profile.endBody", { name: guest?.nickname ?? "" })}
            </p>
            {end.isError ? (
              <p role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg">
                {t("guest.profile.endError")}
              </p>
            ) : null}
            <div className="flex flex-col gap-2.5 pb-4 md:flex-row-reverse md:pb-0">
              <Button variant="danger" size="lg" loading={end.isPending} onClick={() => end.mutate()} className="md:flex-1">
                {t("guest.profile.endConfirm")}
              </Button>
              <Button variant="secondary" size="lg" onClick={close} data-autofocus className="md:flex-1">
                {t("guest.profile.keep")}
              </Button>
            </div>
          </div>
        </div>
      ) : null}
    </Card>
  );
}
