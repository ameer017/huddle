"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import type { ReactNode } from "react";
import { SoonBadge } from "@/components/ui/ui.badge";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { Logo } from "./shell.logo";
import { isActive, navItems } from "./nav.items";

export function SideNav({ footer }: { footer?: ReactNode }) {
  const pathname = usePathname();
  const { t } = useInternationalization();
  return (
    <aside className="sticky top-0 hidden h-dvh w-72 shrink-0 flex-col gap-[22px] border-e border-line bg-bg px-3.5 pb-[18px] pt-[22px] md:flex">
      <div className="px-2">
        <Logo />
      </div>
      <nav aria-label={t("nav.label")} className="flex flex-col gap-1">
        {navItems.map((item) => {
          const base = "flex h-[46px] items-center gap-3 rounded-[var(--radius-control)] px-3 text-[15px]";
          if (item.href === null) {
            return (
              <span key={item.id} aria-disabled="true" className={cx(base, "font-semibold text-muted opacity-60")}>
                <Icon name={item.icon} />
                <span className="min-w-0 flex-1 truncate">{t(item.label)}</span>
                <SoonBadge className="text-[10px]" />
              </span>
            );
          }
          const active = isActive(item.href, pathname);
          return (
            <Link
              key={item.id}
              href={item.href}
              aria-current={active ? "page" : undefined}
              className={cx(base, "transition-colors", active ? "bg-accent-soft font-extrabold text-accent" : "font-semibold text-muted hover:bg-surface hover:text-fg")}
            >
              <Icon name={item.icon} />
              <span className="min-w-0 flex-1 truncate">{t(item.label)}</span>
            </Link>
          );
        })}
      </nav>
      {footer ? <div className="mt-auto">{footer}</div> : null}
    </aside>
  );
}
