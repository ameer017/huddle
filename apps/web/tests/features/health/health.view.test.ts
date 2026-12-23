import { describe, expect, it } from "vitest";
import { deriveHealthView } from "@/features/health/health.view";
import {
  buildErrorResult,
  buildHealthReport,
  buildHealthResult,
  buildHealthViewOptions,
  buildUnreachableResult,
} from "@tests/factories/health.factory";

const options = buildHealthViewOptions();
const row = (view: ReturnType<typeof deriveHealthView>, id: string) => view.rows.find((r) => r.id === id);

describe("deriveHealthView", () => {
  it("shows a checking state before the first answer, with no invented statuses", () => {
    const view = deriveHealthView(null, options);
    expect(view.state).toBe("checking");
    expect(view.tone).toBe("unknown");
    expect(row(view, "api")).toMatchObject({ status: "Checking…", pending: true });
    expect(row(view, "postgres")?.tone).toBe("unknown");
  });

  it("maps a healthy report to green rows", () => {
    const view = deriveHealthView(buildHealthResult(), options);
    expect(view).toMatchObject({ state: "healthy", tone: "ok", title: "All systems healthy" });
    expect(row(view, "redis")).toMatchObject({ status: "Healthy", tone: "ok" });
    expect(view.detail).toContain("localhost:5080");
  });

  it("names the degraded service", () => {
    const view = deriveHealthView(buildHealthResult(buildHealthReport({ checks: { redis: "Degraded" } })), options);
    expect(view).toMatchObject({ state: "degraded", tone: "warn" });
    expect(view.detail).toBe("Redis is degraded");
    expect(row(view, "redis")?.tone).toBe("warn");
  });

  it("explains a 503 as a dependency failure", () => {
    const view = deriveHealthView(buildHealthResult(buildHealthReport({ checks: { postgres: "Unhealthy" } })), options);
    expect(view).toMatchObject({ state: "unhealthy", tone: "danger", title: "A service is down" });
    expect(view.detail).toBe("The API answered 503: PostgreSQL is unhealthy");
    expect(row(view, "api")?.tone).toBe("ok");
  });

  it("marks dependencies unknown when the API is unreachable", () => {
    const view = deriveHealthView(buildUnreachableResult("timeout"), options);
    expect(view).toMatchObject({ state: "unreachable", tone: "danger", title: "Can't reach the API" });
    expect(view.detail).toContain("within 8s");
    expect(row(view, "api")).toMatchObject({ status: "Unreachable", tone: "danger" });
    expect(row(view, "postgres")).toMatchObject({ status: "Unknown", tone: "unknown" });
  });

  it("keeps the correlation ID from an error response", () => {
    const view = deriveHealthView(buildErrorResult(500, "abc-123"), options);
    expect(view).toMatchObject({ state: "error", correlationId: "abc-123", detail: "Unexpected response (HTTP 500)" });
  });

  it("shows an empty state when the API lists no checks", () => {
    const view = deriveHealthView(buildHealthResult(buildHealthReport({ only: {} })), options);
    expect(view.state).toBe("empty");
    expect(view.rows.map((r) => r.id)).toEqual(["web", "realtime", "environment"]);
  });

  it("flags a known check the API left out instead of assuming it is fine", () => {
    const view = deriveHealthView(buildHealthResult(buildHealthReport({ only: { api: "Healthy" } })), options);
    expect(row(view, "redis")).toMatchObject({ status: "Not reported", tone: "unknown" });
  });

  it("never claims realtime works before it exists", () => {
    const view = deriveHealthView(buildHealthResult(), options);
    expect(row(view, "realtime")).toMatchObject({ status: "Not built yet", tone: "unknown" });
  });
});
