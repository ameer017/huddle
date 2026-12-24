import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { Sheet } from "@/components/ui/ui.sheet";

function Page({ onClose = vi.fn() }: { onClose?: () => void }) {
  return (
    <>
      <button type="button">Behind the sheet</button>
      <Sheet open onClose={onClose} labelledBy="title">
        <h2 id="title">Start a room</h2>
        <button type="button" data-autofocus>First</button>
        <button type="button">Last</button>
      </Sheet>
    </>
  );
}

describe("Sheet", () => {
  it("keeps Tab inside the sheet, both ways", async () => {
    const user = userEvent.setup();
    render(<Page />);
    expect(screen.getByRole("button", { name: "First" })).toHaveFocus();
    await user.tab();
    expect(screen.getByRole("button", { name: "Last" })).toHaveFocus();
    await user.tab();
    expect(screen.getByRole("button", { name: "First" })).toHaveFocus();
    await user.tab({ shift: true });
    expect(screen.getByRole("button", { name: "Last" })).toHaveFocus();
    expect(screen.getByRole("button", { name: "Behind the sheet" })).not.toHaveFocus();
  });

  it("closes with Escape", async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();
    render(<Page onClose={onClose} />);
    await user.keyboard("{Escape}");
    expect(onClose).toHaveBeenCalled();
  });
});
