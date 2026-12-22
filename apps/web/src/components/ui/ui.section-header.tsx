import type { ReactNode } from "react";

export function SectionHeader({ id, title, aside }: { id: string; title: string; aside?: ReactNode }) {
  return (
    <div className="flex min-h-11 items-center justify-between gap-3">
      <h2 id={id} className="text-lg font-extrabold tracking-[-0.01em] text-fg">
        {title}
      </h2>
      {aside}
    </div>
  );
}
