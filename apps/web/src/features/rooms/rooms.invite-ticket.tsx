"use client";

import { useCallback, useEffect, useState, useSyncExternalStore } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { inviteLink } from "./rooms.invites";
import { roomLink } from "./rooms.paths";

const noSubscribe = () => () => undefined;

type ShareTicketProps = {
  link: string;
  roomTitle: string;
  admit: string;
  linkLabel: string;
};

/**
 * A room link drawn as an admission ticket, with Copy and (where the device has it) Share.
 * The link is shown in full so it can be selected and copied by hand too.
 */
export function ShareTicket({ link, roomTitle, admit, linkLabel }: ShareTicketProps) {
  const { t } = useInternationalization();
  const [copied, setCopied] = useState<"idle" | "done" | "failed">("idle");
  // The share sheet exists on most phones but not on most desktops; the server never offers it.
  const canShare = useSyncExternalStore(
    noSubscribe,
    () => typeof navigator.share === "function",
    () => false,
  );

  useEffect(() => {
    if (copied !== "done") return;
    const timer = setTimeout(() => setCopied("idle"), 2_000);
    return () => clearTimeout(timer);
  }, [copied]);

  const copy = useCallback(async () => {
    try {
      await navigator.clipboard.writeText(link);
      setCopied("done");
    } catch {
      setCopied("failed");
    }
  }, [link]);

  const share = useCallback(() => {
    void navigator.share({ title: roomTitle, text: t("rooms.invite.shareText", { room: roomTitle }), url: link }).catch(() => undefined);
  }, [link, roomTitle, t]);

  return (
    <div className="flex flex-col gap-3">
      <div className="relative overflow-hidden rounded-[var(--radius-card)] bg-slate px-[18px] pb-4 pt-3.5 text-cream">
        <span aria-hidden="true" className="absolute -start-2.5 top-[46%] size-5 rounded-full bg-surface" />
        <span aria-hidden="true" className="absolute -end-2.5 top-[46%] size-5 rounded-full bg-surface" />
        <p className="text-[11px] font-extrabold uppercase tracking-[0.12em] text-sand">{admit}</p>
        <p className="mt-1 truncate text-lg font-extrabold">{roomTitle}</p>
        <div aria-hidden="true" className="my-3 border-t-2 border-dashed border-cream/25" />
        <label className="block">
          <span className="text-[12px] font-semibold opacity-75">{linkLabel}</span>
          <input
            readOnly
            value={link}
            onFocus={(event) => event.currentTarget.select()}
            dir="ltr"
            className="mt-1 block w-full truncate rounded-lg bg-cream/10 px-2.5 py-2 font-mono text-[13px] text-cream outline-none focus-visible:ring-2 focus-visible:ring-sand"
          />
        </label>
      </div>
      <div className="flex gap-2.5">
        <Button size="lg" onClick={() => void copy()} className="flex-1" data-autofocus>
          <Icon name={copied === "done" ? "check" : "copy"} size={18} strokeWidth={2} />
          {copied === "done" ? t("rooms.invite.copied") : t("rooms.invite.copy")}
        </Button>
        {canShare ? (
          <Button size="lg" variant="secondary" onClick={share} className="flex-1">
            <Icon name="share" size={18} strokeWidth={2} />
            {t("rooms.invite.share")}
          </Button>
        ) : null}
      </div>
      <p role="status" className="min-h-0 text-[13px] text-danger-fg empty:hidden">
        {copied === "failed" ? t("rooms.invite.copyFailed") : ""}
      </p>
    </div>
  );
}

/** A private room's invite, drawn as an admission ticket, with Copy and Share. */
export function InviteTicket({ token, roomTitle }: { token: string; roomTitle: string }) {
  const { t } = useInternationalization();
  return <ShareTicket link={inviteLink(token)} roomTitle={roomTitle} admit={t("rooms.invite.admit")} linkLabel={t("rooms.invite.link")} />;
}

/** A public room's shareable address. Anyone who opens it can join. */
export function PublicRoomTicket({ publicId, roomTitle }: { publicId: string; roomTitle: string }) {
  const { t } = useInternationalization();
  return <ShareTicket link={roomLink(publicId)} roomTitle={roomTitle} admit={t("rooms.invite.publicAdmit")} linkLabel={t("rooms.invite.publicLink")} />;
}
