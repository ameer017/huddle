"use client";

import Link from "next/link";
import { LogoMark } from "@/components/shell/shell.logo";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { GuestAvatar } from "./guest.avatar";
import { GuestBrand, GuestFrame, GuestTopBar } from "./guest.frame";

function RestoringBody() {
  const { t } = useInternationalization();
  return (
    <div role="status" className="flex flex-1 flex-col items-center justify-center gap-5 px-8 py-16 text-center">
      <LogoMark size={52} />
      <span aria-hidden="true" className="size-7 animate-spin rounded-full border-[3px] border-line-strong border-t-accent motion-reduce:animate-none" />
      <div>
        <p className="text-xl font-extrabold tracking-[-0.015em] text-fg">{t("guest.restoring.title")}</p>
        <p className="mt-1.5 text-[15px] leading-relaxed text-muted">{t("guest.restoring.description")}</p>
      </div>
    </div>
  );
}

function UnreachableBody({ onRetry, retrying }: { onRetry: () => void; retrying: boolean }) {
  const { t } = useInternationalization();
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-5 px-8 py-16 text-center">
      <span aria-hidden="true" className="grid size-16 place-items-center rounded-full bg-danger-soft text-danger-fg">
        <Icon name="refresh" size={28} strokeWidth={2} />
      </span>
      <div role="alert">
        <p className="text-xl font-extrabold tracking-[-0.015em] text-fg">{t("guest.unreachable.title")}</p>
        <p className="mt-1.5 text-[15px] leading-relaxed text-muted">{t("guest.unreachable.description")}</p>
      </div>
      <Button size="lg" onClick={onRetry} loading={retrying}>
        {t("guest.unreachable.retry")}
      </Button>
    </div>
  );
}

/** While the app asks the API whether this device already has a guest. */
export function RestoringScreen({ framed = true }: { framed?: boolean }) {
  // In-app reloads already belong to a guest who finished onboarding. Keep the wait off the 18+ frame.
  if (!framed) {
    return (
      <div className="grid min-h-dvh place-items-center bg-bg">
        <RestoringBody />
      </div>
    );
  }
  return (
    <GuestFrame>
      <RestoringBody />
    </GuestFrame>
  );
}

/** The API didn't answer, so we can't tell whether there is a guest. Nothing is guessed. */
export function UnreachableScreen({ onRetry, retrying, framed = true }: { onRetry: () => void; retrying: boolean; framed?: boolean }) {
  if (!framed) {
    return (
      <div className="grid min-h-dvh place-items-center bg-bg">
        <UnreachableBody onRetry={onRetry} retrying={retrying} />
      </div>
    );
  }
  return (
    <GuestFrame>
      <GuestTopBar start={<GuestBrand />} />
      <UnreachableBody onRetry={onRetry} retrying={retrying} />
    </GuestFrame>
  );
}

/** The session ran out (7 days away, or 30 days in all) while the guest was using the app. */
export function SessionEndedScreen() {
  const { t } = useInternationalization();
  return (
    <GuestFrame>
      <GuestTopBar start={<GuestBrand />} />
      <div className="flex flex-1 flex-col gap-6 px-5 pb-8 pt-10">
        <div className="flex flex-col items-center gap-5 text-center">
          <GuestAvatar avatarId="moon" size={96} decorative />
          <div>
            <h1 className="text-[28px] font-extrabold leading-tight tracking-tight text-fg">{t("guest.ended.title")}</h1>
            <p className="mt-2 text-[15px] leading-relaxed text-muted">{t("guest.ended.description")}</p>
          </div>
        </div>
        <p className="rounded-card border border-line bg-surface p-4 text-sm leading-relaxed text-muted">{t("guest.ended.note")}</p>
        <div className="mt-auto pb-safe">
          <Link
            href="/"
            className="flex h-13 items-center justify-center rounded-2xl bg-accent-fill text-base font-extrabold text-on-accent transition-colors hover:bg-accent-fill-hover"
          >
            {t("guest.ended.start")}
          </Link>
        </div>
      </div>
    </GuestFrame>
  );
}
