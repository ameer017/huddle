import type { StatusTone } from "@/components/ui/ui.status-dot";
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

/** Checks the API registers today, in display order. Unknown extra checks are shown after these. */
const KNOWN_CHECKS: ReadonlyArray<{ id: string; name: string }> = [
  { id: "api", name: "API" },
  { id: "postgres", name: "PostgreSQL" },
  { id: "redis", name: "Redis" },
];

const statusTone: Record<HealthStatus, StatusTone> = { Healthy: "ok", Degraded: "warn", Unhealthy: "danger" };

function apiHost(apiBaseUrl: string): string {
  try {
    return new URL(apiBaseUrl).host;
  } catch {
    return apiBaseUrl;
  }
}

export function deriveHealthView(
  result: HealthResult | null,
  { apiBaseUrl, environment, timeoutSeconds }: { apiBaseUrl: string; environment: string; timeoutSeconds: number },
): HealthView {
  const host = apiHost(apiBaseUrl);
  const webRow: HealthRow = { id: "web", name: "Web app", status: "Running", tone: "ok" };
  const realtimeRow: HealthRow = { id: "realtime", name: "Realtime", status: "Not built yet", tone: "unknown" };
  const envRow: HealthRow = { id: "environment", name: "Environment", status: environment, tone: "unknown" };
  const services = (status: string, tone: StatusTone, pending = false): HealthRow[] =>
    KNOWN_CHECKS.map((check) => ({ ...check, status, tone, pending }));
  const frame = (rows: HealthRow[]) => [webRow, ...rows, realtimeRow, envRow];

  if (result === null) {
    return {
      state: "checking",
      tone: "unknown",
      short: "Checking…",
      title: "Checking services…",
      detail: `Asking ${host} for its health`,
      rows: frame(services("Checking…", "unknown", true)),
    };
  }

  if (result.kind === "unreachable") {
    return {
      state: "unreachable",
      tone: "danger",
      short: "API offline",
      title: "Can't reach the API",
      detail:
        result.reason === "timeout"
          ? `No answer from ${host} within ${timeoutSeconds}s`
          : `Couldn't connect to ${host}. Is the API running?`,
      rows: frame([
        { id: "api", name: "API", status: "Unreachable", tone: "danger" },
        { id: "postgres", name: "PostgreSQL", status: "Unknown", tone: "unknown" },
        { id: "redis", name: "Redis", status: "Unknown", tone: "unknown" },
      ]),
    };
  }

  if (result.kind === "error") {
    return {
      state: "error",
      tone: "danger",
      short: "API error",
      title: "The API answered with an error",
      detail: `${result.message} (HTTP ${result.httpStatus})`,
      rows: frame([
        { id: "api", name: "API", status: `Error ${result.httpStatus}`, tone: "danger" },
        { id: "postgres", name: "PostgreSQL", status: "Unknown", tone: "unknown" },
        { id: "redis", name: "Redis", status: "Unknown", tone: "unknown" },
      ]),
      ...(result.correlationId ? { correlationId: result.correlationId } : {}),
    };
  }

  const { report, httpStatus } = result;
  const entries = Object.entries(report.checks);
  if (entries.length === 0) {
    return {
      state: "empty",
      tone: "unknown",
      short: "No checks",
      title: "No checks reported",
      detail: `${host} answered, but listed no services`,
      rows: frame([]),
    };
  }

  const known = KNOWN_CHECKS.map(({ id, name }): HealthRow => {
    const entry = report.checks[id];
    return entry
      ? { id, name, status: entry.status, tone: statusTone[entry.status] }
      : { id, name, status: "Not reported", tone: "unknown" };
  });
  const extra = entries
    .filter(([id]) => !KNOWN_CHECKS.some((check) => check.id === id))
    .map(([id, entry]): HealthRow => ({ id, name: id, status: entry.status, tone: statusTone[entry.status] }));

  const failing = entries.filter(([, entry]) => entry.status !== "Healthy").map(([id]) => known.find((r) => r.id === id)?.name ?? id);
  const overall = report.status;
  const summary: Record<HealthStatus, Pick<HealthView, "state" | "short" | "title">> = {
    Healthy: { state: "healthy", short: "Healthy", title: "All systems healthy" },
    Degraded: { state: "degraded", short: "Degraded", title: "Running, but degraded" },
    Unhealthy: { state: "unhealthy", short: "Unhealthy", title: "A service is down" },
  };
  const detail =
    overall === "Healthy"
      ? `API answered from ${host}`
      : `${httpStatus === 503 ? "The API answered 503: " : ""}${failing.join(", ")} ${failing.length === 1 ? "is" : "are"} ${overall.toLowerCase()}`;

  return { ...summary[overall], tone: statusTone[overall], detail, rows: frame([...known, ...extra]) };
}
