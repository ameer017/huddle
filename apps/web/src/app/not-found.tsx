import Link from "next/link";
import { EmptyState } from "@/components/ui/ui.empty-state";

export default function NotFound() {
  return (
    <div className="grid min-h-[50dvh] place-items-center">
      <EmptyState
        title="Nothing here"
        description="This page doesn't exist, or hasn't been built yet."
        action={
          <Link href="/lobby" className="inline-flex h-11 items-center rounded-[var(--radius-control)] bg-accent-fill px-4 text-sm font-extrabold text-on-accent hover:bg-accent-fill-hover">
            Back to Discover
          </Link>
        }
      />
    </div>
  );
}
