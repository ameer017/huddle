import type { IconName } from "@/components/ui/ui.icon";

export type NavItem = {
  label: string;
  icon: IconName;
  /** null: the destination is not available yet and must not behave like a link. */
  href: string | null;
};

/** The five primary destinations. Order and labels stay fixed as the product grows. */
export const navItems: readonly NavItem[] = [
  { label: "Discover", icon: "discover", href: "/lobby" },
  { label: "Activities", icon: "activities", href: "/activities" },
  { label: "Hangouts", icon: "hangouts", href: "/rooms" },
  { label: "Communities", icon: "communities", href: null },
  { label: "Profile", icon: "profile", href: "/settings" },
];

export function isActive(href: string, pathname: string): boolean {
  return pathname === href || pathname.startsWith(`${href}/`);
}
