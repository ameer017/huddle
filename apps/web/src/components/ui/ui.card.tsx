import type { HTMLAttributes } from "react";
import { cx } from "@/lib/lib.cx";

type CardProps = HTMLAttributes<HTMLElement> & { as?: "div" | "section" | "article" };

export function Card({ as: Tag = "div", className, ...rest }: CardProps) {
  return <Tag className={cx("rounded-[var(--radius-card)] border border-line bg-surface", className)} {...rest} />;
}
