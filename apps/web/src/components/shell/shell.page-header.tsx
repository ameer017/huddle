import type { ReactNode } from "react";
import { ThemeToggle } from "@/features/theme/theme.toggle";

export function PageHeader({ eyebrow, title, description }: { eyebrow?: ReactNode; title: string; description: string }) {
  return (
    <header className="flex items-end justify-between gap-4">
      <div className="flex flex-col gap-1.5 md:gap-1">
        {eyebrow ? <p className="text-sm font-semibold text-warm">{eyebrow}</p> : null}
        <h1 className="text-[30px] font-extrabold leading-[1.15] tracking-[-0.025em] text-fg md:text-4xl md:leading-[1.1] md:tracking-[-0.03em]">
          {title}
        </h1>
        <p className="mt-0.5 text-[15px] leading-normal text-muted md:mt-1 md:text-base">{description}</p>
      </div>
      <div className="hidden md:block">
        <ThemeToggle bordered />
      </div>
    </header>
  );
}
