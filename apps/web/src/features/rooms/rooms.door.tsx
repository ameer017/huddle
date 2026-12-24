import { cx } from "@/lib/lib.cx";

/** Door colours, picked from the room's id so a room keeps its colour everywhere it shows. */
const tones = ["bg-slate text-cream", "bg-warm-icon text-cream", "bg-sand text-slate", "bg-accent-fill text-on-accent"] as const;

export function doorTone(publicId: string): string {
  let hash = 0;
  for (const char of publicId) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
  return tones[hash % tones.length] ?? tones[0];
}

/**
 * Every room is a door: an arched tile in the room's colour with the first letter of its name.
 * Decorative, because the name is always written next to it.
 */
export function DoorTile({ publicId, title, size = 52, knock = false, className }: { publicId: string; title: string; size?: number; knock?: boolean; className?: string }) {
  const initial = Array.from(title.trim())[0]?.toUpperCase() ?? "";
  return (
    <span
      aria-hidden="true"
      className={cx("relative grid shrink-0 place-items-center rounded-t-full rounded-b-[10px] font-extrabold", doorTone(publicId), knock && "hover-knock", className)}
      style={{ width: size, height: Math.round(size * 1.12), fontSize: Math.round(size * 0.4) }}
    >
      <span className="translate-y-0.5">{initial}</span>
      <span className="absolute end-[11%] top-[64%] size-[6%] min-h-[3px] min-w-[3px] rounded-full bg-current opacity-45" />
    </span>
  );
}
