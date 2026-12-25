import type { Metadata } from "next";
import type { ReactNode } from "react";
import { SideNav } from "@/components/shell/nav.side";
import { GuestSidebarCard } from "@/features/guest/guest.header-avatar";
import { GuestGate } from "@/features/guest/guest.gate";
import { privateRobots } from "@/lib/lib.seo";

export const metadata: Metadata = { robots: privateRobots };

/**
 * Inside a room the conversation gets the whole phone screen: no app header or bottom nav, just the room's own header
 * with Back and Leave. Desktop keeps the sidebar.
 */
export default function RoomLayout({ children }: { children: ReactNode }) {
  return (
    <GuestGate>
      <div className="flex h-dvh">
        <SideNav footer={<GuestSidebarCard />} />
        <main id="main" className="flex min-w-0 flex-1 flex-col">
          {children}
        </main>
      </div>
    </GuestGate>
  );
}
