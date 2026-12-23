import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { HealthPanel } from "@/features/health/health.panel";
import { deriveHealthView } from "@/features/health/health.view";
import { buildErrorResult, buildHealthReport, buildHealthResult, buildHealthViewOptions } from "@tests/factories/health.factory";

const options = buildHealthViewOptions();

describe("HealthPanel", () => {
  it("renders the loading state with no service statuses", () => {
    render(<HealthPanel view={deriveHealthView(null, options)} checking checkedAt={null} onRefresh={() => {}} titleId="t" />);
    expect(screen.getByRole("status")).toHaveTextContent("Checking services…");
    expect(screen.queryByText("Healthy")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: /check again/i })).toHaveAttribute("aria-busy", "true");
  });

  it("renders each service from a real report", () => {
    const view = deriveHealthView(buildHealthResult(buildHealthReport({ checks: { redis: "Unhealthy" } })), options);
    render(<HealthPanel view={view} checking={false} checkedAt={new Date()} onRefresh={() => {}} titleId="t" />);
    const services = screen.getByRole("list", { name: "Services" });
    const redis = within(services).getByText("Redis").closest("li")!;
    expect(redis).toHaveTextContent("Unhealthy");
    expect(screen.getByRole("status")).toHaveTextContent("A service is down");
  });

  it("shows the error state with the correlation ID and lets the user retry", async () => {
    const onRefresh = vi.fn();
    const view = deriveHealthView(buildErrorResult(500, "abc-123"), options);
    render(<HealthPanel view={view} checking={false} checkedAt={new Date()} onRefresh={onRefresh} titleId="t" />);
    expect(screen.getByText(/abc-123/)).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: /check again/i }));
    expect(onRefresh).toHaveBeenCalledOnce();
  });

  it("shows the empty state", () => {
    const view = deriveHealthView(buildHealthResult(buildHealthReport({ only: {} })), options);
    render(<HealthPanel view={view} checking={false} checkedAt={new Date()} onRefresh={() => {}} titleId="t" />);
    expect(screen.getByRole("status")).toHaveTextContent("No checks reported");
  });
});
