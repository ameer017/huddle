"use client";

import { Badge } from "@/components/ui/ui.badge";
import { Button } from "@/components/ui/ui.button";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { RoomSummary } from "./rooms.api";
import { DoorTile } from "./rooms.door";
import { SeatDots } from "./rooms.seats";
import { timeLeft } from "./rooms.time";

type RoomCardProps = { room: RoomSummary; onJoin: (room: RoomSummary) => void; joining: boolean; disabled: boolean };

/** One open room: its door, name, seats and a Join button. */
export function RoomCard({ room, onJoin, joining, disabled }: RoomCardProps) {
  const { t, format } = useInternationalization();
  const full = room.occupancy >= room.capacity;
  const headingId = `room-${room.publicId}`;
  return (
    <li className="flex items-center gap-3.5 rounded-[var(--radius-card)] border border-line bg-surface p-3.5 transition-colors hover:border-line-strong">
      <DoorTile publicId={room.publicId} title={room.title} size={46} knock />
      <div className="min-w-0 flex-1">
        <h3 id={headingId} className="truncate text-[15px] font-extrabold text-fg">
          {room.title}
        </h3>
        <SeatDots occupancy={room.occupancy} capacity={room.capacity} className="mt-1.5" />
        <p className="mt-1.5 text-[13px] text-muted">
          <span className="font-semibold text-fg">{t("rooms.here", { count: room.occupancy, capacity: room.capacity })}</span>
          {" · "}
          {t("rooms.closesIn", { time: timeLeft(room.expiresAt, format) })}
        </p>
      </div>
      {full ? (
        <Badge>{t("rooms.full")}</Badge>
      ) : (
        <Button variant="secondary" aria-describedby={headingId} loading={joining} disabled={disabled && !joining} onClick={() => onJoin(room)} className="h-10 px-3.5">
          {t("rooms.join")}
        </Button>
      )}
    </li>
  );
}
