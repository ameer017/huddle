"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { isActive, navItems } from "./nav.items";

export function BottomNav() {
  const pathname = usePathname();
  const { t } = useInternationalization();
  return (
    <nav
      aria-label={t("nav.label")}
      className="fixed inset-x-0 bottom-0 z-30 grid grid-cols-5 border-t border-line bg-nav px-1 pt-2 backdrop-blur-md pb-safe md:hidden"
    >
      {navItems.map((item) => {
        const body = (active: boolean) => (
          <>
            <span className={cx("grid h-[30px] w-[52px] place-items-center rounded-full transition-colors", active && "bg-accent-soft")}>
              <Icon name={item.icon} size={22} />
            </span>
            {/* 10px with a hair of tightening so the longest label (French "Communautés") fits a 360px-wide phone. */}
            <span className={cx("max-w-full truncate text-[10px] tracking-[-0.01em]", active ? "font-extrabold" : "font-semibold")}>{t(item.label)}</span>
          </>
        );
        const base = "flex min-h-[52px] min-w-0 flex-col items-center justify-center gap-1";
        if (item.href === null) {
          return (
            <span key={item.id} aria-disabled="true" className={cx(base, "text-muted opacity-50")}>
              {body(false)}
              <span className="sr-only">{t("common.comingSoon")}</span>
            </span>
          );
        }
        const active = isActive(item.href, pathname);
        return (
          <Link key={item.id} href={item.href} aria-current={active ? "page" : undefined} className={cx(base, active ? "text-accent" : "text-muted")}>
            {body(active)}
          </Link>
        );
      })}
    </nav>
  );
}
