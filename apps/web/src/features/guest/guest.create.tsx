"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState, useSyncExternalStore, type FormEvent } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { isGuestApiError } from "./guest.api";
import { GuestAvatar } from "./guest.avatar";
import { isAvatarId, randomAvatarId, type AvatarId } from "./guest.avatars";
import { GuestFrame, GuestTopBar } from "./guest.frame";
import { AvatarPicker, NicknameField } from "./guest.identity-fields";
import { isValidNickname, randomNickname } from "./guest.nickname";
import { useGuestRoute } from "./guest.route";
import { RestoringScreen, UnreachableScreen } from "./guest.status-screens";
import { useSaveGuestProfile } from "./guest.use-session";
import { nextWithInvite, pendingInvite, withInvite } from "@/features/rooms/rooms.invites";

/** Step 2: pick a nickname and an avatar. Saving them completes onboarding. */
const noSubscribe = () => () => undefined;

export function CreateGuestScreen() {
  const save = useSaveGuestProfile();
  // Once saved, this screen opens the lobby itself (with the "You're in" note), so the route waits.
  // A 403 stays here long enough to explain that age must be confirmed, then the form sends the guest to entry.
  const route = useGuestRoute("attested", {
    hold: save.isPending || save.isSuccess || isGuestApiError(save.error, "forbidden"),
  });
  if (route.status === "unreachable") return <UnreachableScreen onRetry={route.retry} retrying={route.retrying} />;
  if (route.status !== "ready" || !route.guest) return <RestoringScreen />;
  return <CreateGuestForm save={save} initialNickname={route.guest.nickname} initialAvatar={route.guest.avatarId} />;
}

type CreateGuestFormProps = {
  save: ReturnType<typeof useSaveGuestProfile>;
  initialNickname: string | null;
  initialAvatar: string | null;
};

function CreateGuestForm({ save, initialNickname, initialAvatar }: CreateGuestFormProps) {
  const { t } = useInternationalization();
  const router = useRouter();
  // An invite opened before onboarding stays in the address; going back to the front door keeps it.
  const inviteFromAddress = useSyncExternalStore(noSubscribe, () => pendingInvite(), () => null);
  // A random start, so "Join the lobby" works in one tap. Either can be changed before joining.
  const [nickname, setNickname] = useState(() => initialNickname ?? randomNickname());
  const [avatar, setAvatar] = useState<AvatarId>(() => (isAvatarId(initialAvatar) ? initialAvatar : randomAvatarId()));
  const [tried, setTried] = useState(false);

  const shuffle = useCallback(() => setAvatar((current) => randomAvatarId(Math.random, current)), []);
  const randomName = useCallback(() => setNickname((current) => randomNickname(Math.random, current)), []);

  const { mutate, isPending } = save;
  const join = useCallback(
    (event: FormEvent) => {
      event.preventDefault();
      setTried(true);
      if (isPending || !isValidNickname(nickname)) return;
      mutate({ nickname: nickname.trim(), avatarId: avatar }, { onSuccess: () => router.push(nextWithInvite("/lobby?joined=1")) });
    },
    [nickname, avatar, isPending, mutate, router],
  );

  const ageRequired = isGuestApiError(save.error, "forbidden");
  // A 401 is handled by the route (the session ended). A 403 means age was skipped, so go back to entry.
  const saveFailed = save.isError && !isGuestApiError(save.error, "unauthorized") && !ageRequired;
  const shownName = nickname.trim() || t("guest.create.namePlaceholder");

  useEffect(() => {
    if (ageRequired) router.replace(nextWithInvite("/"));
  }, [ageRequired, router]);

  return (
    <GuestFrame>
      <GuestTopBar
        start={
          <div className="flex items-center gap-1">
            <Link href={withInvite("/", inviteFromAddress)} aria-label={t("guest.create.back")} className="-ms-2.5 grid size-11 place-items-center rounded-control text-fg hover:bg-elevated">
              <Icon name="back" size={22} strokeWidth={2} className="rtl:-scale-x-100" />
            </Link>
            <span className="text-sm font-bold text-muted">{t("guest.create.step")}</span>
          </div>
        }
      />
      <form onSubmit={join} noValidate className="flex flex-1 flex-col gap-6 px-5 pb-6 pt-3">
        <div>
          <h1 className="text-[30px] font-extrabold leading-[1.12] tracking-tight text-fg">{t("guest.create.title")}</h1>
          <p className="mt-1.5 text-[15px] leading-relaxed text-muted">{t("guest.create.description")}</p>
        </div>

        <div className="flex items-center gap-4 rounded-feature border border-line bg-surface p-4" aria-live="polite">
          <GuestAvatar avatarId={avatar} nickname={nickname} size={64} decorative />
          <div className="min-w-0">
            <p className="truncate text-xl font-extrabold tracking-[-0.015em] text-fg">{shownName}</p>
            <p className="mt-0.5 text-[13px] font-semibold text-muted">{t("guest.create.previewHint")}</p>
          </div>
        </div>

        <NicknameField value={nickname} onChange={setNickname} onRandom={randomName} showError={tried} />

        <div className="flex flex-col gap-2">
          <div className="flex items-center justify-between">
            <span id="avatar-label" className="text-sm font-bold text-fg">
              {t("guest.fields.avatar")}
            </span>
            <button type="button" onClick={shuffle} className="inline-flex h-11 items-center gap-1.5 rounded-control px-2 text-sm font-bold text-accent hover:bg-accent-soft">
              <Icon name="shuffle" size={17} strokeWidth={2} />
              {t("guest.create.shuffle")}
            </button>
          </div>
          <AvatarPicker value={avatar} onChange={setAvatar} layout="grid" labelledBy="avatar-label" />
        </div>

        {ageRequired ? (
          <p role="alert" className="rounded-card bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg">
            {t("guest.fields.ageRequired")}
          </p>
        ) : null}
        {saveFailed ? (
          <p role="alert" className="rounded-card bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg">
            {isGuestApiError(save.error, "invalid") ? t("guest.fields.nicknameError") : t("guest.create.saveError")}
          </p>
        ) : null}

        <div className="mt-auto pb-safe">
          <Button type="submit" size="lg" loading={save.isPending} className="w-full">
            {save.isPending ? t("guest.create.saving") : t("guest.create.join")}
          </Button>
        </div>
      </form>
    </GuestFrame>
  );
}
