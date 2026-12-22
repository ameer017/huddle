import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { HealthPanel } from "./health.panel";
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

describe("HealthPanel", () => {
  it("renders the loading state with no service statuses", () => {
    render(<HealthPanel view={deriveHealthView(null, options)} checking checkedAt={null} onRefresh={() => {}} titleId="t" />);
    expect(screen.getByRole("status")).toHaveTextContent("Checking services…");
    expect(screen.queryByText("Healthy")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: /check again/i })).toHaveAttribute("aria-busy", "true");
  });

  it("renders each service from a real report", () => {
    const view = deriveHealthView(
      { kind: "report", httpStatus: 503, report: { status: "Unhealthy", checks: { api: { status: "Healthy" }, postgres: { status: "Healthy" }, redis: { status: "Unhealthy" } } } },
      options,
    );
    render(<HealthPanel view={view} checking={false} checkedAt={new Date()} onRefresh={() => {}} titleId="t" />);
    const services = screen.getByRole("list", { name: "Services" });
    const redis = within(services).getByText("Redis").closest("li")!;
    expect(redis).toHaveTextContent("Unhealthy");
    expect(screen.getByRole("status")).toHaveTextContent("A service is down");
  });

  it("shows the error state with the correlation ID and lets the user retry", async () => {
    const onRefresh = vi.fn();
    const view = deriveHealthView({ kind: "error", httpStatus: 500, message: "Internal Server Error", correlationId: "abc-123" }, options);
    render(<HealthPanel view={view} checking={false} checkedAt={new Date()} onRefresh={onRefresh} titleId="t" />);
    expect(screen.getByText(/abc-123/)).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: /check again/i }));
    expect(onRefresh).toHaveBeenCalledOnce();
  });

  it("shows the empty state", () => {
    const view = deriveHealthView({ kind: "report", httpStatus: 200, report: { status: "Healthy", checks: {} } }, options);
    render(<HealthPanel view={view} checking={false} checkedAt={new Date()} onRefresh={() => {}} titleId="t" />);
    expect(screen.getByRole("status")).toHaveTextContent("No checks reported");
  });
});
