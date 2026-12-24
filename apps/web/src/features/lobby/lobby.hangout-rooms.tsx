"use client";

import Link from "next/link";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { SectionHeader } from "@/components/ui/ui.section-header";
import { Skeleton } from "@/components/ui/ui.skeleton";
import { DoorTile } from "@/features/rooms/rooms.door";
import { roomPath } from "@/features/rooms/rooms.paths";
import { SeatDots } from "@/features/rooms/rooms.seats";
import { usePublicRooms } from "@/features/rooms/rooms.use-rooms";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { lobbyPanel, lobbyPanelBody } from "./lobby.panel";

const linkStyle = "inline-flex min-h-11 items-center gap-1 text-sm font-extrabold text-accent hover:underline";

/** The lobby's peek at Hangouts: up to three open rooms from the API, a way to start one, or a retry if they couldn't load. */
export function HangoutRooms() {
  const { t } = useInternationalization();
  const rooms = usePublicRooms();
  const top = (rooms.data ?? []).filter((room) => room.occupancy < room.capacity).slice(0, 3);

  return (
    <section aria-labelledby="hangout-rooms" className={lobbyPanel}>
      <SectionHeader
        id="hangout-rooms"
        title={t("lobby.rooms.title")}
        aside={
          <Link href="/rooms" className={linkStyle}>
            {t("lobby.rooms.seeAll")}
          </Link>
        }
      />
      {rooms.isPending ? (
        <div aria-hidden="true" className="flex flex-col gap-2.5">
          <Skeleton className="h-14 w-full rounded-[var(--radius-card)]" />
          <Skeleton className="h-14 w-full rounded-[var(--radius-card)]" />
        </div>
      ) : rooms.isError && top.length === 0 ? (
        <div role="alert" className={`${lobbyPanelBody} items-center px-[18px] py-[22px] text-center md:items-start md:p-0 md:text-start`}>
          <div className="flex flex-col items-center gap-3 md:flex-row md:items-start md:gap-4">
            <span className="grid size-14 shrink-0 place-items-center rounded-[18px] bg-danger-soft text-danger-fg md:size-[52px] md:rounded-2xl">
              <Icon name="refresh" size={26} strokeWidth={2} />
            </span>
            <div>
              <p className="text-[15px] font-bold text-fg">{t("rooms.errorTitle")}</p>
              <p className="mt-1 text-sm leading-relaxed text-muted">{t("rooms.errorDescription")}</p>
            </div>
          </div>
          <Button variant="secondary" loading={rooms.isFetching} onClick={() => void rooms.refetch()}>
            {t("rooms.room.retry")}
          </Button>
        </div>
      ) : top.length > 0 ? (
        <ul className="flex flex-col gap-2">
          {top.map((room) => (
            <li key={room.publicId}>
              <Link
                href={roomPath(room.publicId)}
                className="flex items-center gap-3 rounded-[var(--radius-card)] border border-line bg-surface p-3 transition-colors hover:border-line-strong"
              >
                <DoorTile publicId={room.publicId} title={room.title} size={36} knock />
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-[15px] font-extrabold text-fg">{room.title}</span>
                  <SeatDots occupancy={room.occupancy} capacity={room.capacity} className="mt-1" />
                </span>
                <span className="text-[13px] font-semibold text-muted">{t("rooms.here", { count: room.occupancy, capacity: room.capacity })}</span>
              </Link>
            </li>
          ))}
        </ul>
      ) : (
        <div className={`${lobbyPanelBody} items-center px-[18px] py-[22px] text-center md:items-start md:p-0 md:text-start`}>
          <div className="flex flex-col items-center gap-3 md:flex-row md:items-start md:gap-4">
            <span className="grid size-14 shrink-0 place-items-center rounded-[18px] bg-warm-soft text-warm-icon md:size-[52px] md:rounded-2xl">
              <Icon name="door" size={28} strokeWidth={1.8} />
            </span>
            <div>
              <p className="text-[15px] font-bold text-fg">{t("lobby.rooms.emptyTitle")}</p>
              <p className="mt-1 text-sm leading-relaxed text-muted">{t("lobby.rooms.emptyDescription")}</p>
            </div>
          </div>
          <Link href="/rooms" className="inline-flex h-11 items-center justify-center gap-2 rounded-[var(--radius-control)] border border-line bg-elevated px-4 text-sm font-bold text-fg hover:border-line-strong">
            {t("lobby.rooms.start")}
          </Link>
        </div>
      )}
    </section>
  );
}
