import { SoonBadge } from "@/components/ui/ui.badge";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { SectionHeader } from "@/components/ui/ui.section-header";
import { lobbyPanel, lobbyPanelBody } from "./lobby.panel";

/** Rooms arrive in Phase 3. No room list or count is shown until the API serves real rooms. */
export function HangoutRooms() {
  return (
    <section aria-labelledby="hangout-rooms" className={lobbyPanel}>
      <SectionHeader id="hangout-rooms" title="Hangout rooms" aside={<span className="text-[13px] font-semibold text-muted">Live soon</span>} />
      <div className={`${lobbyPanelBody} items-center px-[18px] py-[22px] text-center md:items-start md:p-0 md:text-left`}>
        <div className="flex flex-col items-center gap-3 md:flex-row md:items-start md:gap-4">
          <span className="grid size-14 shrink-0 place-items-center rounded-[18px] bg-warm-soft text-warm-icon md:size-[52px] md:rounded-2xl">
            <Icon name="chat" size={28} strokeWidth={1.8} />
          </span>
          <div>
            <p className="text-[15px] font-bold text-fg">No rooms are open right now</p>
            <p className="mt-1 text-sm leading-relaxed text-muted">
              Public and private rooms arrive next. Start one and invite friends, or drop into a stranger&apos;s.
            </p>
          </div>
        </div>
        <Button variant="secondary" unavailable trailing={<SoonBadge tone="plain" />}>
          Start a room
        </Button>
      </div>
    </section>
  );
}
