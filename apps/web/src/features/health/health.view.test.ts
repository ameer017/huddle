import { describe, expect, it } from "vitest";
import type { HealthResult } from "./health.fetch";
import { createFormatter, createTranslator } from "@/internationalization/internationalization.translate";
import { en } from "@/internationalization/messages/messages.en";
import { deriveHealthView, type HealthViewOptions } from "./health.view";

const options: HealthViewOptions = {
  apiBaseUrl: "http://localhost:5080",
  environment: "development",
  timeoutSeconds: 8,
  t: createTranslator(en),
  formatList: createFormatter("en").list,
};
const row = (view: ReturnType<typeof deriveHealthView>, id: string) => view.rows.find((r) => r.id === id);

const report = (status: "Healthy" | "Degraded" | "Unhealthy", checks: Record<string, "Healthy" | "Degraded" | "Unhealthy">, httpStatus = 200): HealthResult => ({
  kind: "report",
  httpStatus,
  report: { status, checks: Object.fromEntries(Object.entries(checks).map(([k, v]) => [k, { status: v }])) },
});

describe("deriveHealthView", () => {
  it("shows a checking state before the first answer, with no invented statuses", () => {
    const view = deriveHealthView(null, options);
    expect(view.state).toBe("checking");
    expect(view.tone).toBe("unknown");
    expect(row(view, "api")).toMatchObject({ status: "Checking…", pending: true });
    expect(row(view, "postgres")?.tone).toBe("unknown");
  });

  it("maps a healthy report to green rows", () => {
    const view = deriveHealthView(report("Healthy", { api: "Healthy", postgres: "Healthy", redis: "Healthy" }), options);
    expect(view).toMatchObject({ state: "healthy", tone: "ok", title: "All systems healthy" });
    expect(row(view, "redis")).toMatchObject({ status: "Healthy", tone: "ok" });
    expect(view.detail).toContain("localhost:5080");
  });

  it("names the degraded service", () => {
    const view = deriveHealthView(report("Degraded", { api: "Healthy", postgres: "Healthy", redis: "Degraded" }), options);
    expect(view).toMatchObject({ state: "degraded", tone: "warn" });
    expect(view.detail).toBe("Redis is degraded");
    expect(row(view, "redis")?.tone).toBe("warn");
  });

  it("explains a 503 as a dependency failure", () => {
    const view = deriveHealthView(report("Unhealthy", { api: "Healthy", postgres: "Unhealthy", redis: "Healthy" }, 503), options);
    expect(view).toMatchObject({ state: "unhealthy", tone: "danger", title: "A service is down" });
    expect(view.detail).toBe("The API answered 503: PostgreSQL is unhealthy");
    expect(row(view, "api")?.tone).toBe("ok");
  });

  it("marks dependencies unknown when the API is unreachable", () => {
    const view = deriveHealthView({ kind: "unreachable", reason: "timeout" }, options);
    expect(view).toMatchObject({ state: "unreachable", tone: "danger", title: "Can't reach the API" });
    expect(view.detail).toContain("within 8s");
    expect(row(view, "api")).toMatchObject({ status: "Unreachable", tone: "danger" });
    expect(row(view, "postgres")).toMatchObject({ status: "Unknown", tone: "unknown" });
  });

  it("keeps the correlation ID from an error response", () => {
    const view = deriveHealthView({ kind: "error", httpStatus: 500, correlationId: "abc-123" }, options);
    expect(view).toMatchObject({ state: "error", correlationId: "abc-123", detail: "Unexpected response (HTTP 500)" });
  });

  it("shows an empty state when the API lists no checks", () => {
    const view = deriveHealthView(report("Healthy", {}), options);
    expect(view.state).toBe("empty");
    expect(view.rows.map((r) => r.id)).toEqual(["web", "realtime", "environment"]);
  });

  it("flags a known check the API left out instead of assuming it is fine", () => {
    const view = deriveHealthView(report("Healthy", { api: "Healthy" }), options);
    expect(row(view, "redis")).toMatchObject({ status: "Not reported", tone: "unknown" });
  });

  it("never claims realtime works before it exists", () => {
    const view = deriveHealthView(report("Healthy", { api: "Healthy", postgres: "Healthy", redis: "Healthy" }), options);
    expect(row(view, "realtime")).toMatchObject({ status: "Not built yet", tone: "unknown" });
  });
});
