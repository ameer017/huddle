import type { ReactNode } from "react";
import { DevStatusChip, DevStatusSidebarChip } from "@/features/health/health.dev-status-chip";
import { DevStatusProvider } from "@/features/health/health.dev-status-provider";
import { GuestHeaderAvatar, GuestSidebarCard } from "@/features/guest/guest.header-avatar";
import { ThemeToggle } from "@/features/theme/theme.toggle";
import { LanguageMenu } from "@/internationalization/internationalization.language-control";
import { isDevStatusEnabled } from "@/lib/lib.config";
import { BottomNav } from "./nav.bottom";
import { Logo } from "./shell.logo";
import { SideNav } from "./nav.side";

export function AppShell({ children }: { children: ReactNode }) {
  const devStatus = isDevStatusEnabled();
  const shell = (
    <div className="min-h-dvh md:flex">
      <SideNav
        footer={
          <div className="flex flex-col gap-1.5">
            <div className="flex items-center gap-0.5">
              <LanguageMenu placement="up" />
              <ThemeToggle />
            </div>
            <GuestSidebarCard />
            {devStatus ? <DevStatusSidebarChip /> : null}
          </div>
        }
      />
      <div className="min-w-0 flex-1">
        <header className="sticky top-0 z-20 flex items-center justify-between border-b border-line bg-nav pb-1.5 ps-5 pe-4 pt-[max(env(safe-area-inset-top),14px)] backdrop-blur-md md:hidden">
          <Logo />
          <div className="flex items-center gap-0.5">
            {devStatus ? <DevStatusChip /> : null}
            <LanguageMenu compact />
            <ThemeToggle />
            <GuestHeaderAvatar />
          </div>
        </header>
        <main id="main" className="mx-auto w-full max-w-1080px px-5 pb-32 pt-3.5 md:px-10 md:pb-12 md:pt-7">
          {children}
        </main>
      </div>
      <BottomNav />
    </div>
  );
  return devStatus ? <DevStatusProvider>{shell}</DevStatusProvider> : shell;
}
