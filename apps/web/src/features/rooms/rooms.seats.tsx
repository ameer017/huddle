"use client";

import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";

/** A row of seats, filled for the people in the room, so you can see how busy it is at a glance. */
export function SeatDots({ occupancy, capacity, className }: { occupancy: number; capacity: number; className?: string }) {
  const { t } = useInternationalization();
  const taken = Math.min(occupancy, capacity);
  return (
    <span role="img" aria-label={t("rooms.seatsTaken", { count: taken, capacity })} className={cx("flex flex-wrap items-center gap-[3px]", className)}>
      {Array.from({ length: capacity }, (_, index) => (
        <span key={index} className={cx("size-[7px] rounded-full", index < taken ? "bg-accent" : "border border-line-strong")} />
      ))}
    </span>
  );
}
