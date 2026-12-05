import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it } from "vitest";
import AppMenu from "./Menu";

afterEach(() => {
  cleanup();
});

describe("AppMenu", () => {
  it("offers Grid Owners under Ext. Providers, linking to /company/gridowners", async () => {
    render(
      <MemoryRouter>
        <AppMenu horizontal />
      </MemoryRouter>,
    );

    fireEvent.click(screen.getByRole("tab", { name: "Ext. Providers" }));

    const item = await screen.findByRole("menuitem", { name: "Grid Owners" });
    expect(item).toHaveAttribute("href", "/company/gridowners");
  });

  it("highlights the Ext. Providers tab on the Grid Owners page", () => {
    render(
      <MemoryRouter initialEntries={["/company/gridowners"]}>
        <AppMenu horizontal />
      </MemoryRouter>,
    );

    expect(screen.getByRole("tab", { name: "Ext. Providers" })).toHaveAttribute("aria-selected", "true");
  });
});
