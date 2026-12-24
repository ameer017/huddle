"use client";

import { useRouter } from "next/navigation";
import { useCallback } from "react";
import { Button } from "@/components/ui/ui.button";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { AvatarCluster, GuestBrand, GuestFrame, GuestTopBar } from "./guest.frame";
import { useGuestRoute } from "./guest.route";
import { RestoringScreen } from "./guest.status-screens";
import { useStartGuest } from "./guest.use-session";
import { takePendingInvitePath } from "@/features/rooms/rooms.invites";

/** The front door: who Huddle is for, the 18+ notice, and one button in. */
export function EntryScreen() {
  const route = useGuestRoute("entry");
  const start = useStartGuest();
  const router = useRouter();
  const { t } = useInternationalization();

  const { mutate } = start;
  const begin = useCallback(() => {
    mutate(undefined, {
      onSuccess: (guest) => router.push(guest.hasCompletedOnboarding && guest.ageAttested ? takePendingInvitePath("/lobby") : "/welcome"),
    });
  }, [mutate, router]);

  // An unreachable API here is shown inline, next to the button that will try again.
  if (route.status === "loading") return <RestoringScreen />;
  const failed = start.isError || route.status === "unreachable";

  return (
    <GuestFrame>
      <GuestTopBar start={<GuestBrand />} />
      <div className="flex flex-1 flex-col gap-6 px-5 pb-6 pt-4">
        <AvatarCluster variant="compact" />
        <div className="flex flex-col gap-2">
          <p className="text-sm font-semibold text-warm">{t("guest.entry.eyebrow")}</p>
          <h1 className="text-[30px] font-extrabold leading-[1.12] tracking-[-0.025em] text-fg">{t("guest.entry.title")}</h1>
          <p className="text-[15px] leading-relaxed text-muted">{t("guest.entry.description")}</p>
        </div>

        <section aria-labelledby="adults-only" className="flex gap-3.5 rounded-[var(--radius-card)] border border-line bg-surface p-4">
          <span aria-hidden="true" className="grid size-11 shrink-0 place-items-center rounded-full bg-warm-soft text-[15px] font-extrabold text-warm">
            {t("guest.entry.adultsBadge")}
          </span>
          <div>
            <h2 id="adults-only" className="text-[15px] font-extrabold text-fg">
              {t("guest.entry.adultsTitle")}
            </h2>
            <p className="mt-0.5 text-sm leading-relaxed text-muted">{t("guest.entry.adultsBody")}</p>
          </div>
        </section>

        {failed ? (
          <div role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-4">
            <p className="text-[15px] font-extrabold text-danger-fg">{t("guest.entry.errorTitle")}</p>
            <p className="mt-0.5 text-sm leading-relaxed text-fg">{t("guest.entry.errorBody")}</p>
          </div>
        ) : null}

        <div className="mt-auto flex flex-col gap-3 pb-safe">
          <Button size="lg" onClick={begin} loading={start.isPending} aria-describedby="entry-fine-print" className="w-full">
            {failed ? t("guest.entry.retry") : t("guest.entry.start")}
          </Button>
          <p id="entry-fine-print" className="text-center text-[13px] leading-relaxed text-muted">
            {t("guest.entry.finePrint")}
          </p>
        </div>
      </div>
    </GuestFrame>
  );
}
