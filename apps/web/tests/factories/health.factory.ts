import type { HealthReport, HealthResult, HealthStatus } from "@/features/health/health.fetch";
import type { HealthViewOptions } from "@/features/health/health.view";
import { createFormatter, createTranslator } from "@/internationalization/internationalization.translate";
import { en } from "@/internationalization/messages/messages.en";

export const TEST_API_BASE_URL = "http://localhost:5080";

type CheckStatuses = Record<string, HealthStatus>;

/** The three services the API checks today, all healthy. Override only the ones a test cares about. */
const allHealthy: CheckStatuses = { api: "Healthy", postgres: "Healthy", redis: "Healthy" };

/**
 * A /health body. The overall status follows the worst check unless a test sets it.
 * `buildHealthReport({ checks: { redis: "Unhealthy" } })` → Unhealthy, with api and postgres still Healthy.
 * Pass `only` to replace the default checks instead of merging, e.g. `{ only: {} }` for no checks.
 */
export function buildHealthReport({
  checks,
  only,
  status,
}: { checks?: CheckStatuses; only?: CheckStatuses; status?: HealthStatus } = {}): HealthReport {
  const statuses = only ?? { ...allHealthy, ...checks };
  const values = Object.values(statuses);
  const worst: HealthStatus = values.includes("Unhealthy") ? "Unhealthy" : values.includes("Degraded") ? "Degraded" : "Healthy";
  return {
    status: status ?? worst,
    checks: Object.fromEntries(Object.entries(statuses).map(([name, value]) => [name, { status: value }])),
  };
}

/** The API answered with a report. The HTTP status is 503 when the report is Unhealthy, like the real API. */
export function buildHealthResult(report: HealthReport = buildHealthReport(), httpStatus?: number): HealthResult {
  return { kind: "report", report, httpStatus: httpStatus ?? (report.status === "Unhealthy" ? 503 : 200) };
}

export function buildUnreachableResult(reason: "timeout" | "network" = "network"): HealthResult {
  return { kind: "unreachable", reason };
}

export function buildErrorResult(httpStatus = 500, correlationId?: string): HealthResult {
  return { kind: "error", httpStatus, ...(correlationId ? { correlationId } : {}) };
}

/** Options deriveHealthView needs, in English, pointed at the test API. */
export function buildHealthViewOptions(overrides: Partial<HealthViewOptions> = {}): HealthViewOptions {
  return {
    apiBaseUrl: TEST_API_BASE_URL,
    environment: "development",
    timeoutSeconds: 8,
    t: createTranslator(en),
    formatList: createFormatter("en").list,
    ...overrides,
  };
}
