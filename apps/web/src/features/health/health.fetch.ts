export type HealthStatus = "Healthy" | "Degraded" | "Unhealthy";

export type HealthReport = {
  status: HealthStatus;
  checks: Record<string, { status: HealthStatus }>;
};

/** What one request to the API's /health endpoint produced. */
export type HealthResult =
  /** The API answered with a health report. 503 still carries a report: a dependency is down, not the API. */
  | { kind: "report"; report: HealthReport; httpStatus: number }
  /** The API could not be reached at all. */
  | { kind: "unreachable"; reason: "timeout" | "network" }
  /** The API answered, but not with a health report (wrong route, server error, malformed body). */
  /** message is the API's Problem Details title when it sent one; the UI supplies a translated fallback. */
  | { kind: "error"; httpStatus: number; message?: string; correlationId?: string };

export const HEALTH_TIMEOUT_MS = 10_000;

const statuses: readonly HealthStatus[] = ["Healthy", "Degraded", "Unhealthy"];

function isHealthStatus(value: unknown): value is HealthStatus {
  return typeof value === "string" && (statuses as readonly string[]).includes(value);
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function parseHealthReport(body: unknown): HealthReport | null {
  if (!isRecord(body) || !isHealthStatus(body.status) || !isRecord(body.checks)) return null;
  const checks: HealthReport["checks"] = {};
  for (const [name, entry] of Object.entries(body.checks)) {
    if (!isRecord(entry) || !isHealthStatus(entry.status)) return null;
    checks[name] = { status: entry.status };
  }
  return { status: body.status, checks };
}

async function readJson(response: Response): Promise<unknown> {
  try {
    return await response.json();
  } catch {
    return undefined;
  }
}

export async function fetchHealth(
  baseUrl: string,
  { signal, timeoutMs = HEALTH_TIMEOUT_MS, fetchImpl = fetch }: { signal?: AbortSignal; timeoutMs?: number; fetchImpl?: typeof fetch } = {},
): Promise<HealthResult> {
  const controller = new AbortController();
  let timedOut = false;
  const timer = setTimeout(() => {
    timedOut = true;
    controller.abort();
  }, timeoutMs);
  const forwardAbort = () => controller.abort();
  signal?.addEventListener("abort", forwardAbort, { once: true });

  try {
    const response = await fetchImpl(`${baseUrl}/health`, {
      method: "GET",
      headers: { Accept: "application/json" },
      cache: "no-store",
      credentials: "omit",
      signal: controller.signal,
    });
    const body = await readJson(response);

    if (response.status === 200 || response.status === 503) {
      const report = parseHealthReport(body);
      if (report) return { kind: "report", report, httpStatus: response.status };
    }

    const problem = isRecord(body) ? body : {};
    return {
      kind: "error",
      httpStatus: response.status,
      ...(typeof problem.title === "string" ? { message: problem.title } : {}),
      ...(typeof problem.correlationId === "string" ? { correlationId: problem.correlationId } : {}),
    };
  } catch (error) {
    if (signal?.aborted) throw error;
    return { kind: "unreachable", reason: timedOut ? "timeout" : "network" };
  } finally {
    clearTimeout(timer);
    signal?.removeEventListener("abort", forwardAbort);
  }
}
