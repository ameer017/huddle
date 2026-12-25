import type { Metadata } from "next";
import type { ReactNode } from "react";
import { AppShell } from "@/components/shell/shell.app";
import { GuestGate } from "@/features/guest/guest.gate";
import { privateRobots } from "@/lib/lib.seo";

export const metadata: Metadata = { robots: privateRobots };

/** Every page inside the app needs a guest who finished onboarding. */
export default function AppLayout({ children }: { children: ReactNode }) {
  return (
    <GuestGate>
      <AppShell>{children}</AppShell>
    </GuestGate>
  );
}
