"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, type ReactNode } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon, type IconName } from "@/components/ui/ui.icon";
import { activityById, type Activity } from "@/features/activities/activities.catalog";
import { useGuestSession } from "@/features/guest/guest.use-session";
import { roomPath } from "@/features/rooms/rooms.paths";
import { localeInfo } from "@/internationalization/internationalization.config";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";
import { isMatchApiError, QUEUE_TTL_MS, SMALLER_GROUP_WAIT_MS, type MatchTicket } from "./matchmaking.api";
import type { LobbyConnectionFactory } from "./matchmaking.hub";
import { EndedTable, MatchDoor, MatchTable } from "./matchmaking.table";
import { requestFrom, searchStartedAt, useCurrentSearch, useDeclineMatch, useLeaveQueue, useStartMatch, type LobbyLink } from "./matchmaking.use-match";

/** How long "Search again" waits after the API says there were too many searches. It doesn't say how long, so this is a short guess. */
export const BUSY_COOLDOWN_MS = 10_000;
/** "You're in!" shows for this long before the room opens. */
export const FOUND_DELAY_MS = 2_500;

const linkButton = "inline-flex h-13 items-center justify-center gap-2 rounded-2xl px-6 text-base font-extrabold transition-colors";
const secondaryLink = cx(linkButton, "border border-line bg-elevated text-fg hover:border-line-strong");

/** A clock that ticks once a second while `active`. */
function useNow(active: boolean): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!active) return;
    const id = setInterval(() => setNow(Date.now()), 1_000);
    return () => clearInterval(id);
  }, [active]);
  return now;
}

/** 0:07, 1:42. */
function useClock() {
  const { format } = useInternationalization();
  return (ms: number) => {
    const total = Math.max(0, Math.floor(ms / 1_000));
    return `${format.number(Math.floor(total / 60))}:${format.number(total % 60, { minimumIntegerDigits: 2 })}`;
  };
}

type Step = "todo" | "now" | "done";

function Steps({ steps }: { steps: [MessageKey, Step][] }) {
  const { t } = useInternationalization();
  return (
    <ol aria-label={t("matchmaking.progress")} className="grid w-full max-w-[460px] grid-cols-3 gap-2">
      {steps.map(([label, state]) => (
        <li key={label} aria-current={state === "now" ? "step" : undefined} className="flex flex-col gap-1.5 text-start">
          <span className={cx("h-1.5 rounded-full", state === "todo" ? "bg-elevated" : state === "done" ? "bg-ok" : "bg-accent")} />
          <span className={cx("text-xs", state === "todo" ? "font-bold text-muted" : state === "now" ? "font-extrabold text-fg" : "font-bold text-fg")}>{t(label)}</span>
        </li>
      ))}
    </ol>
  );
}

function Honest() {
  const { t } = useInternationalization();
  return (
    <p className="flex items-start gap-2 text-[13px] font-semibold leading-snug text-muted">
      <Icon name="shield" size={16} strokeWidth={2.2} className="mt-px shrink-0" />
      <span>{t("matchmaking.honest")}</span>
    </p>
  );
}

function Banner({ tone, icon, children }: { tone: "warn" | "info"; icon: "spin" | IconName; children: ReactNode }) {
  return (
    <div role="status" className={cx("mx-3 mt-1.5 flex min-h-[46px] items-center gap-2.5 rounded-[var(--radius-card)] px-3.5 py-2 text-sm font-bold", tone === "warn" ? "bg-warn-soft text-warn-fg" : "bg-accent-soft text-fg")}>
      {icon === "spin" ? (
        <span aria-hidden="true" className="size-4 shrink-0 animate-spin rounded-full border-[2.5px] border-current border-e-transparent motion-reduce:animate-none" />
      ) : (
        <Icon name={icon} size={18} strokeWidth={2.2} className="shrink-0" />
      )}
      <span>{children}</span>
    </div>
  );
}

function players(ticket: MatchTicket, activity: Activity, t: ReturnType<typeof useInternationalization>["t"]) {
  return ticket.preferredGroupSize !== null ? t("matchmaking.playersExact", { count: ticket.preferredGroupSize }) : t("matchmaking.playersRange", { min: activity.players.min, max: activity.players.max });
}

/** The side panel on wide screens: what this search is for. */
function SearchFacts({ ticket, activity }: { ticket: MatchTicket; activity: Activity }) {
  const { t } = useInternationalization();
  const facts: [MessageKey, string][] = [
    ["matchmaking.game", t(activity.title)],
    ["matchmaking.size", players(ticket, activity, t)],
  ];
  if (ticket.language) facts.push(["matchmaking.language", localeInfo[ticket.language].label]);
  return (
    <aside aria-labelledby="search-facts" className="hidden w-[340px] shrink-0 rounded-[var(--radius-feature)] border border-line bg-surface p-5 lg:block">
      <h2 id="search-facts" className="text-lg font-extrabold tracking-[-0.01em] text-fg">
        {t("matchmaking.yourSearch")}
      </h2>
      <dl className="mt-2">
        {facts.map(([label, value]) => (
          <div key={label} className="flex min-h-[46px] items-center justify-between gap-3 border-b border-line last:border-b-0">
            <dt className="text-sm text-muted">{t(label)}</dt>
            <dd className="text-[15px] font-extrabold text-fg">{value}</dd>
          </div>
        ))}
      </dl>
      <div className="mt-4">
        <Honest />
      </div>
    </aside>
  );
}

type WaitingProps = {
  ticket: MatchTicket;
  now: number;
  link: LobbyLink;
  resumed: boolean;
  avatarId: string | null | undefined;
  nickname: string | null | undefined;
  myPublicId: string | null | undefined;
  onLeave: () => void;
  leaving: boolean;
  leaveFailed: boolean;
};

function Waiting({ ticket, now, link, resumed, avatarId, nickname, myPublicId, onLeave, leaving, leaveFailed }: WaitingProps) {
  const { t } = useInternationalization();
  const clock = useClock();
  const activity = activityById(ticket.activity);
  const elapsed = now - searchStartedAt(ticket);
  const widening = elapsed >= SMALLER_GROUP_WAIT_MS;
  const game = t(activity.title);
  // A custom search asks for one size, so that's the table; a quick one fills up to the game's maximum.
  const tableSize = ticket.preferredGroupSize ?? activity.players.max;
  const seated = ticket.waiting.length > 0 ? ticket.waiting.length : 1;
  const needed = tableSize;
  const short = seated < needed;
  const filters = ticket.language ? `${players(ticket, activity, t)} · ${localeInfo[ticket.language].label}` : players(ticket, activity, t);

  return (
    <div className="flex flex-1 flex-col">
      <header className="flex min-h-16 items-center justify-between gap-3 px-5 pt-3 md:px-8">
        <div className="flex min-w-0 flex-col">
          <span className="text-xs font-extrabold uppercase tracking-[0.08em] text-muted">{t(ticket.mode === "custom" ? "matchmaking.custom" : "matchmaking.quick")}</span>
          <span className="truncate text-base font-extrabold text-fg">{game}</span>
        </div>
        <span className="inline-flex h-8 shrink-0 items-center rounded-full border border-line bg-surface px-3 text-[13px] font-bold text-muted">{filters}</span>
      </header>

      {link === "reconnecting" ? <Banner tone="warn" icon="spin">{t("matchmaking.reconnecting")}</Banner> : null}
      {link === "offline" ? <Banner tone="warn" icon="refresh">{t("matchmaking.offline")}</Banner> : null}
      {link !== "reconnecting" && link !== "offline" && resumed ? <Banner tone="info" icon="refresh">{t("matchmaking.resumed")}</Banner> : null}

      <div className="flex flex-1 items-center justify-center gap-14 px-6 pb-4 pt-3 md:px-10">
        <section aria-labelledby="search-title" className="flex w-full max-w-[460px] flex-col items-center text-center">
          <div className="md:hidden">
            <MatchTable avatarId={avatarId} nickname={nickname} waiting={ticket.waiting} myPublicId={myPublicId} empty={Math.max(0, tableSize - 1)} dimmed={link === "reconnecting"} />
          </div>
          <div className="hidden md:block">
            <MatchTable avatarId={avatarId} nickname={nickname} waiting={ticket.waiting} myPublicId={myPublicId} empty={Math.max(0, tableSize - 1)} dimmed={link === "reconnecting"} large />
          </div>
          <p className="mt-3 inline-flex h-8 items-center gap-2 rounded-full border border-line bg-surface px-3.5 text-sm font-extrabold tabular-nums text-fg">
            <span aria-hidden="true" className={cx("animate-soft-pulse size-2 rounded-full", link === "reconnecting" ? "bg-warn" : "bg-accent")} />
            <span aria-hidden="true">{t("matchmaking.clock", { time: clock(elapsed), limit: clock(QUEUE_TTL_MS) })}</span>
          </p>
          <h1 id="search-title" aria-live="polite" className="mt-3.5 text-[26px] font-extrabold leading-tight tracking-[-0.025em] text-fg md:text-[32px]">
            {short ? t("matchmaking.needMoreTitle") : widening ? t("matchmaking.wideningTitle") : t("matchmaking.searchingTitle", { game })}
          </h1>
          <p className="mt-2 text-[15px] leading-relaxed text-muted md:text-base">
            {short
              ? t("matchmaking.needMoreBody", { count: seated, min: needed })
              : widening
                ? t("matchmaking.wideningBody", { min: activity.players.min })
                : t("matchmaking.searchingBody", { max: tableSize })}
          </p>
          <div className="mt-6 w-full">
            <Steps
              steps={[
                ["matchmaking.stepFull", widening ? "done" : "now"],
                ["matchmaking.stepSmaller", widening ? "now" : "todo"],
                ["matchmaking.stepRoom", "todo"],
              ]}
            />
          </div>
        </section>
        <SearchFacts ticket={ticket} activity={activity} />
      </div>

      <div className="flex flex-col gap-3 px-5 pb-[max(1.75rem,env(safe-area-inset-bottom))] md:mx-auto md:w-full md:max-w-[460px] lg:max-w-none lg:flex-row lg:justify-center">
        <div className="lg:hidden">
          <Honest />
        </div>
        {leaveFailed ? (
          <p role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-3 text-sm font-semibold text-danger-fg">
            {t("matchmaking.leaveFailed")}
          </p>
        ) : null}
        <Button variant="secondary" size="lg" onClick={onLeave} loading={leaving} className="lg:w-[460px]">
          <Icon name="close" size={18} strokeWidth={2.2} />
          {t("matchmaking.leave")}
        </Button>
      </div>
    </div>
  );
}

function Found({ ticket, avatarId, nickname, onNotNow, declining, declineFailed }: { ticket: MatchTicket; avatarId: string | null | undefined; nickname: string | null | undefined; onNotNow: () => void; declining: boolean; declineFailed: boolean }) {
  const { t } = useInternationalization();
  const clock = useClock();
  const activity = activityById(ticket.activity);
  const tookMs = ticket.matchedAt ? Date.parse(ticket.matchedAt) - searchStartedAt(ticket) : null;
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-5 px-6 py-10 text-center">
      <MatchDoor avatarId={avatarId} nickname={nickname} />
      {tookMs !== null ? (
        <p className="inline-flex h-8 items-center gap-2 rounded-full border border-line bg-surface px-3.5 text-sm font-extrabold tabular-nums text-fg">
          <span aria-hidden="true" className="size-2 rounded-full bg-ok" />
          {t("matchmaking.matchedAt", { time: clock(tookMs) })}
        </p>
      ) : null}
      <div role="status" className="max-w-sm">
        <h1 className="text-[28px] font-extrabold leading-tight tracking-[-0.025em] text-fg">{t("matchmaking.foundTitle")}</h1>
        <p className="mt-2 text-[15px] leading-relaxed text-muted">{t("matchmaking.foundBody", { game: t(activity.title) })}</p>
      </div>
      <div className="flex w-full max-w-xs flex-col gap-2.5">
        {declineFailed ? (
          <p role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-3 text-sm font-semibold text-danger-fg">
            {t("matchmaking.declineFailed")}
          </p>
        ) : null}
        {ticket.roomPublicId ? (
          <Link href={roomPath(ticket.roomPublicId)} className={cx(linkButton, "bg-accent-fill text-on-accent hover:bg-accent-fill-hover")}>
            {t("matchmaking.go")}
          </Link>
        ) : null}
        <Button variant="ghost" onClick={onNotNow} loading={declining}>
          {t("matchmaking.notNow")}
        </Button>
      </div>
    </div>
  );
}

type ResultProps = {
  avatarId: string | null | undefined;
  nickname: string | null | undefined;
  badge: { icon: IconName; tone: string };
  title: string;
  body: string;
  primary?: { label: string; onClick: () => void; loading?: boolean; disabled?: boolean };
  secondary: { label: MessageKey; href: string };
  third?: { label: MessageKey; href: string };
};

/** A search that ended, or couldn't start: what happened, and what to do next. */
function Result({ avatarId, nickname, badge, title, body, primary, secondary, third }: ResultProps) {
  const { t } = useInternationalization();
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-5 px-6 py-10 text-center">
      <EndedTable
        avatarId={avatarId}
        nickname={nickname}
        badge={
          <span className={cx("grid size-10 place-items-center rounded-full", badge.tone)}>
            <Icon name={badge.icon} size={20} strokeWidth={2.4} />
          </span>
        }
      />
      <div role="alert" className="max-w-sm">
        <h1 className="text-[26px] font-extrabold leading-tight tracking-[-0.025em] text-fg">{title}</h1>
        <p className="mt-2 text-[15px] leading-relaxed text-muted">{body}</p>
      </div>
      <div className="flex w-full max-w-xs flex-col gap-2.5">
        {primary ? (
          <Button size="lg" onClick={primary.onClick} loading={primary.loading} disabled={primary.disabled} className="tabular-nums">
            {primary.label}
          </Button>
        ) : null}
        <Link href={secondary.href} className={primary ? secondaryLink : cx(linkButton, "bg-accent-fill text-on-accent hover:bg-accent-fill-hover")}>
          {t(secondary.label)}
        </Link>
        {third ? (
          <Link href={third.href} className="inline-flex h-11 items-center justify-center text-[15px] font-extrabold text-accent">
            {t(third.label)}
          </Link>
        ) : null}
      </div>
    </div>
  );
}

/**
 * The waiting screen for Quick Match and Custom match: your seat at the table while the API looks for a group,
 * then straight into the matched room. `fresh` is true right after starting the search, so it doesn't say "welcome back".
 */
export function MatchScreen({ fresh = false, connect }: { fresh?: boolean; connect?: LobbyConnectionFactory }) {
  const { t } = useInternationalization();
  const router = useRouter();
  const clock = useClock();
  const { data: guest } = useGuestSession();
  const search = useCurrentSearch(connect ? { connect } : {});
  const start = useStartMatch();
  const leave = useLeaveQueue();
  const decline = useDeclineMatch();
  const [restarted, setRestarted] = useState(false);
  const [staying, setStaying] = useState(false);

  const ticket = search.data;
  const busySince = start.isError && isMatchApiError(start.error, "rateLimited") ? start.submittedAt : null;
  const now = useNow(ticket?.status === "queued" || busySince !== null);
  const avatarId = guest?.avatarId;
  const nickname = guest?.nickname;

  const roomId = ticket?.status === "matched" && !staying ? ticket.roomPublicId : null;
  useEffect(() => {
    if (!roomId) return;
    const id = setTimeout(() => router.push(roomPath(roomId)), FOUND_DELAY_MS);
    return () => clearTimeout(id);
  }, [roomId, router]);

  const searchAgain = (from: MatchTicket) => {
    setRestarted(true);
    start.mutate(requestFrom(from));
  };

  // Searching again failed: say why, over whatever ended before.
  if (start.isError && ticket && ticket.status !== "queued" && ticket.status !== "matched") {
    if (busySince !== null) {
      const left = BUSY_COOLDOWN_MS - (now - busySince);
      return (
        <Result
          avatarId={avatarId}
          nickname={nickname}
          badge={{ icon: "clock", tone: "bg-warn-soft text-warn-fg" }}
          title={t("matchmaking.busyTitle")}
          body={t("matchmaking.busyBody")}
          primary={left > 0 ? { label: t("matchmaking.busyWait", { time: clock(left + 999) }), onClick: () => undefined, disabled: true } : { label: t("matchmaking.searchAgain"), onClick: () => searchAgain(ticket), loading: start.isPending }}
          secondary={{ label: "matchmaking.browse", href: "/rooms" }}
        />
      );
    }
    return (
      <Result
        avatarId={avatarId}
        nickname={nickname}
        badge={{ icon: "alert", tone: "bg-danger-soft text-danger-fg" }}
        title={t("matchmaking.errorTitle")}
        body={t("matchmaking.errorBody")}
        primary={{ label: t("matchmaking.tryAgain"), onClick: () => searchAgain(ticket), loading: start.isPending }}
        secondary={{ label: "matchmaking.browse", href: "/rooms" }}
      />
    );
  }

  if (ticket === undefined) {
    if (search.isError) {
      return (
        <Result
          avatarId={avatarId}
          nickname={nickname}
          badge={{ icon: "alert", tone: "bg-danger-soft text-danger-fg" }}
          title={t("matchmaking.unreachableTitle")}
          body={t("matchmaking.unreachableBody")}
          primary={{ label: t("matchmaking.tryAgain"), onClick: () => void search.refetch(), loading: search.isFetching }}
          secondary={{ label: "matchmaking.browse", href: "/rooms" }}
        />
      );
    }
    return (
      <div role="status" className="flex flex-1 flex-col items-center justify-center gap-5 px-6 text-center">
        <span aria-hidden="true" className="size-9 animate-spin rounded-full border-[3px] border-line-strong border-t-accent motion-reduce:animate-none" />
        <p className="text-lg font-extrabold text-fg">{t("matchmaking.checking")}</p>
      </div>
    );
  }

  if (ticket === null) {
    return (
      <Result
        avatarId={avatarId}
        nickname={nickname}
        badge={{ icon: "bolt", tone: "bg-accent-soft text-accent" }}
        title={t("matchmaking.noneTitle")}
        body={t("matchmaking.noneBody")}
        secondary={{ label: "matchmaking.pickGame", href: "/lobby" }}
        third={{ label: "matchmaking.browse", href: "/rooms" }}
      />
    );
  }

  if (ticket.status === "queued") {
    return (
      <Waiting
        ticket={ticket}
        now={now}
        link={search.link}
        resumed={!fresh && !restarted}
        avatarId={avatarId}
        nickname={nickname}
        myPublicId={guest?.publicId}
        leaving={leave.isPending}
        leaveFailed={leave.isError && !isMatchApiError(leave.error, "conflict")}
        onLeave={() => leave.mutate(undefined, { onSuccess: () => router.push("/lobby") })}
      />
    );
  }

  if (ticket.status === "matched") {
    return (
      <Found
        ticket={ticket}
        avatarId={avatarId}
        nickname={nickname}
        declining={decline.isPending}
        declineFailed={decline.isError}
        onNotNow={() => {
          // Stop the automatic move into the room; leave only once the match is really turned down.
          setStaying(true);
          decline.mutate(undefined, { onSuccess: () => router.push("/lobby") });
        }}
      />
    );
  }

  const game = t(activityById(ticket.activity).title);
  if (ticket.status === "expired") {
    return (
      <Result
        avatarId={avatarId}
        nickname={nickname}
        badge={{ icon: "clock", tone: "bg-elevated text-fg" }}
        title={t("matchmaking.timeoutTitle")}
        body={t("matchmaking.timeoutBody", { game })}
        primary={{ label: t("matchmaking.searchAgain"), onClick: () => searchAgain(ticket), loading: start.isPending }}
        secondary={{ label: "matchmaking.startRoom", href: "/rooms" }}
        third={{ label: "matchmaking.pickGame", href: "/lobby" }}
      />
    );
  }

  return (
    <Result
      avatarId={avatarId}
      nickname={nickname}
      badge={{ icon: "refresh", tone: "bg-warn-soft text-warn-fg" }}
      title={t("matchmaking.droppedTitle")}
      body={t("matchmaking.droppedBody")}
      primary={{ label: t("matchmaking.searchAgain"), onClick: () => searchAgain(ticket), loading: start.isPending }}
      secondary={{ label: "matchmaking.pickGame", href: "/lobby" }}
    />
  );
}
