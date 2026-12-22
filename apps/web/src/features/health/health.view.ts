import type { StatusTone } from "@/components/ui/ui.status-dot";
import type { Formatter, MessageKey, Translate } from "@/internationalization/internationalization.translate";
import type { HealthResult, HealthStatus } from "./health.fetch";

export type HealthState = "checking" | "healthy" | "degraded" | "unhealthy" | "empty" | "unreachable" | "error";

export type HealthRow = { id: string; name: string; status: string; tone: StatusTone; pending?: boolean };

export type HealthView = {
  state: HealthState;
  tone: StatusTone;
  /** Short label for the collapsed chip. */
  short: string;
  title: string;
  detail: string;
  rows: HealthRow[];
  correlationId?: string;
};

export type HealthViewOptions = {
  apiBaseUrl: string;
  environment: "development" | "production";
  timeoutSeconds: number;
  t: Translate;
  formatList: Formatter["list"];
};

/** Checks the API registers today, in display order. Product names, the same in every language. */
const KNOWN_CHECKS: ReadonlyArray<{ id: string; name: string }> = [
  { id: "api", name: "API" },
  { id: "postgres", name: "PostgreSQL" },
  { id: "redis", name: "Redis" },
];

const statusTone: Record<HealthStatus, StatusTone> = { Healthy: "ok", Degraded: "warn", Unhealthy: "danger" };
const statusKey: Record<HealthStatus, MessageKey> = {
  Healthy: "health.status.healthy",
  Degraded: "health.status.degraded",
  Unhealthy: "health.status.unhealthy",
};

function apiHost(apiBaseUrl: string): string {
  try {
    return new URL(apiBaseUrl).host;
  } catch {
    return apiBaseUrl;
  }
}

export function deriveHealthView(
  result: HealthResult | null,
  { apiBaseUrl, environment, timeoutSeconds, t, formatList }: HealthViewOptions,
): HealthView {
  const host = apiHost(apiBaseUrl);
  const webRow: HealthRow = { id: "web", name: t("health.rows.web"), status: t("health.status.running"), tone: "ok" };
  const realtimeRow: HealthRow = { id: "realtime", name: t("health.rows.realtime"), status: t("health.status.notBuilt"), tone: "unknown" };
  const envRow: HealthRow = { id: "environment", name: t("health.rows.environment"), status: t(`health.environment.${environment}`), tone: "unknown" };
  const services = (status: string, tone: StatusTone, pending = false): HealthRow[] =>
    KNOWN_CHECKS.map((check) => ({ ...check, status, tone, pending }));
  const frame = (rows: HealthRow[]) => [webRow, ...rows, realtimeRow, envRow];
  const unknownDependencies = (api: HealthRow): HealthRow[] => [
    api,
    { id: "postgres", name: "PostgreSQL", status: t("health.status.unknown"), tone: "unknown" },
    { id: "redis", name: "Redis", status: t("health.status.unknown"), tone: "unknown" },
  ];

  if (result === null) {
    return {
      state: "checking",
      tone: "unknown",
      short: t("health.short.checking"),
      title: t("health.summary.checking"),
      detail: t("health.detail.checking", { host }),
      rows: frame(services(t("health.status.checking"), "unknown", true)),
    };
  }

  if (result.kind === "unreachable") {
    return {
      state: "unreachable",
      tone: "danger",
      short: t("health.short.offline"),
      title: t("health.summary.unreachable"),
      detail: result.reason === "timeout" ? t("health.detail.timeout", { host, seconds: timeoutSeconds }) : t("health.detail.network", { host }),
      rows: frame(unknownDependencies({ id: "api", name: "API", status: t("health.status.unreachable"), tone: "danger" })),
    };
  }

  if (result.kind === "error") {
    return {
      state: "error",
      tone: "danger",
      short: t("health.short.error"),
      title: t("health.summary.error"),
      detail: t("health.detail.error", { code: result.httpStatus }),
      rows: frame(unknownDependencies({ id: "api", name: "API", status: t("health.status.error", { code: result.httpStatus }), tone: "danger" })),
      ...(result.correlationId ? { correlationId: result.correlationId } : {}),
    };
  }

  const { report, httpStatus } = result;
  const entries = Object.entries(report.checks);
  if (entries.length === 0) {
    return {
      state: "empty",
      tone: "unknown",
      short: t("health.short.empty"),
      title: t("health.summary.empty"),
      detail: t("health.detail.empty", { host }),
      rows: frame([]),
    };
  }

  const known = KNOWN_CHECKS.map(({ id, name }): HealthRow => {
    const entry = report.checks[id];
    return entry
      ? { id, name, status: t(statusKey[entry.status]), tone: statusTone[entry.status] }
      : { id, name, status: t("health.status.notReported"), tone: "unknown" };
  });
  const extra = entries
    .filter(([id]) => !KNOWN_CHECKS.some((check) => check.id === id))
    .map(([id, entry]): HealthRow => ({ id, name: id, status: t(statusKey[entry.status]), tone: statusTone[entry.status] }));

  const overall = report.status;
  const rows = frame([...known, ...extra]);
  const tone = statusTone[overall];

  if (overall === "Healthy") {
    return { state: "healthy", tone, short: t("health.short.healthy"), title: t("health.summary.healthy"), detail: t("health.detail.healthy", { host }), rows };
  }

  const failing = entries.filter(([, entry]) => entry.status !== "Healthy").map(([id]) => known.find((r) => r.id === id)?.name ?? id);
  const services_ = formatList(failing);
  // One/many is enough while these sentences only name services. Before a sentence shows a count,
  // switch to Intl.PluralRules: Arabic has six plural forms.
  const one = failing.length === 1;
  const sentence =
    overall === "Degraded"
      ? t(one ? "health.detail.degradedOne" : "health.detail.degradedMany", { services: services_ })
      : t(one ? "health.detail.unhealthyOne" : "health.detail.unhealthyMany", { services: services_ });
  const detail = httpStatus === 503 ? t("health.detail.http503", { detail: sentence }) : sentence;

  return overall === "Degraded"
    ? { state: "degraded", tone, short: t("health.short.degraded"), title: t("health.summary.degraded"), detail, rows }
    : { state: "unhealthy", tone, short: t("health.short.unhealthy"), title: t("health.summary.unhealthy"), detail, rows };
}
