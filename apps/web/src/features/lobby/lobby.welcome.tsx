"use client";

import { useState } from "react";
import { Icon } from "@/components/ui/ui.icon";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useGuestSession } from "@/features/guest/guest.use-session";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { PeopleOnline } from "./lobby.people-online";

/** The lobby greeting, with the guest's real nickname and avatar. `justJoined` adds a one-time note after onboarding. */
export function LobbyWelcome({ justJoined = false }: { justJoined?: boolean }) {
  const { data: guest } = useGuestSession();
  const { t } = useInternationalization();
  const [showJoined, setShowJoined] = useState(justJoined);

  return (
    <div className="flex flex-col gap-5">
      {showJoined ? (
        <div role="status" className="flex items-start gap-3 rounded-card bg-ok-soft py-2 ps-4 pe-1.5">
          <Icon name="check" size={20} strokeWidth={2.6} className="mt-2.5 shrink-0 text-ok-fg" />
          <p className="flex-1 py-2.5 text-sm font-semibold leading-snug text-fg">{t("guest.welcome.joined")}</p>
          <button
            type="button"
            onClick={() => setShowJoined(false)}
            aria-label={t("guest.welcome.dismiss")}
            className="grid size-11 shrink-0 place-items-center rounded-control text-muted hover:text-fg"
          >
            <Icon name="close" size={18} strokeWidth={2} />
          </button>
        </div>
      ) : null}
      <header className="flex items-start justify-between gap-4">
        <div className="flex min-w-0 items-center gap-4">
          {guest ? <GuestAvatar avatarId={guest.avatarId} nickname={guest.nickname} size={56} decorative className="hidden min-[380px]:inline-block" /> : null}
          <div className="flex flex-col gap-1.5 md:gap-1">
            {guest?.nickname ? <p className="text-sm font-semibold text-warm">{t("guest.welcome.greeting", { name: guest.nickname })}</p> : null}
            <h1 className="text-[30px] font-extrabold leading-[1.15] tracking-tight text-fg md:text-4xl md:leading-[1.1] md:tracking-[-0.03em]">{t("lobby.title")}</h1>
          </div>
        </div>
        <PeopleOnline />
      </header>
      <p className="-mt-2 text-[15px] leading-normal text-muted md:text-base">{t("lobby.description")}</p>
    </div>
  );
}
