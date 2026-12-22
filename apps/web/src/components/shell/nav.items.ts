import type { IconName } from "@/components/ui/ui.icon";
import type { MessageKey } from "@/internationalization/internationalization.translate";

export type NavItem = {
  id: string;
  label: MessageKey;
  icon: IconName;
  /** null: the destination is not available yet and must not behave like a link. */
  href: string | null;
};

/** The five primary destinations. Order and labels stay fixed as the product grows. */
export const navItems: readonly NavItem[] = [
  { id: "discover", label: "nav.discover", icon: "discover", href: "/lobby" },
  { id: "activities", label: "nav.activities", icon: "activities", href: "/activities" },
  { id: "hangouts", label: "nav.hangouts", icon: "hangouts", href: "/rooms" },
  { id: "communities", label: "nav.communities", icon: "communities", href: null },
  { id: "profile", label: "nav.profile", icon: "profile", href: "/settings" },
];

export function isActive(href: string, pathname: string): boolean {
  return pathname === href || pathname.startsWith(`${href}/`);
}
