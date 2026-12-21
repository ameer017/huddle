import Link from "next/link";

export function LogoMark({ size = 34 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 34 34" aria-hidden="true" focusable="false">
      <rect width="34" height="34" rx="11" className="fill-logo" />
      <circle cx="12" cy="14" r="4" className="fill-cream" />
      <circle cx="22" cy="14" r="4" className="fill-cream" opacity="0.75" />
      <path
        d="M7 25.5c1.2-3.4 3.4-5 5-5s3.8 1.6 5 5M17 25.5c1.2-3.4 3.4-5 5-5s3.8 1.6 5 5"
        className="stroke-cream"
        strokeWidth="2.2"
        strokeLinecap="round"
        fill="none"
      />
    </svg>
  );
}

export function Logo() {
  return (
    <Link href="/lobby" className="inline-flex min-h-11 items-center gap-2.5 rounded-xl" aria-label="Huddle, go to Discover">
      <LogoMark />
      <span className="text-[21px] font-extrabold tracking-[-0.02em] text-fg">huddle</span>
    </Link>
  );
}
