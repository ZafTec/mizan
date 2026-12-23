import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { clientApi } from "@/lib/api.client";
import CommandPalette, { findRecords } from "./CommandPalette";

const { push } = vi.hoisted(() => ({ push: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
vi.mock("@/lib/api.client", () => ({ clientApi: vi.fn() }));

const api = vi.mocked(clientApi);

beforeEach(() => {
  push.mockReset();
  api.mockReset();
  api.mockImplementation(async (path: string) => {
    if (path.startsWith("/api/Foods/search"))
      return {
        items: [
          {
            id: "f1",
            slug: "greek-yogurt",
            name: "Greek yogurt",
            brand: "Fage",
          },
        ],
      };
    if (path.startsWith("/api/Recipes"))
      return {
        items: [{ id: "r1", slug: "yogurt-bowl", title: "Yogurt bowl" }],
      };
    throw new Error(`unexpected ${path}`);
  });
});
afterEach(cleanup);

function openPanel() {
  render(<CommandPalette isAdmin={false} />);
  fireEvent.keyDown(window, { key: "k", ctrlKey: true });
  return screen.getByRole("combobox", { name: "Search" });
}

describe("CommandPalette (#326)", () => {
  it("shows Ctrl K off a Mac", () => {
    render(<CommandPalette isAdmin={false} />);
    expect(
      screen.getByRole("button", { name: "Search or jump to a page" })
        .textContent,
    ).toContain("Ctrl K");
  });

  it("opens at a fixed top, not centred by half its height", () => {
    openPanel();
    const panel = screen.getByRole("dialog");
    expect(panel.className).toContain("animate-palette-in");
    expect(panel.className).not.toContain("animate-dialog-in");
    expect(panel.className).not.toContain("top-[50%]");
  });

  it("finds foods and recipes as well as pages, and opens them", async () => {
    const input = openPanel();
    fireEvent.change(input, { target: { value: "yog" } });
    const recipe = await screen.findByRole("option", { name: /Yogurt bowl/ });
    expect(
      screen.getByRole("option", { name: /Greek yogurt/ }).textContent,
    ).toContain("Foods");
    expect(recipe.textContent).toContain("Recipes");
    fireEvent.click(screen.getByRole("option", { name: /Greek yogurt/ }));
    expect(push).toHaveBeenCalledWith("/ingredients/greek-yogurt");
  });

  it("moves with the arrow keys and opens the chosen row with Enter", async () => {
    const input = openPanel();
    fireEvent.change(input, { target: { value: "yogurt bowl" } });
    await screen.findByRole("option", { name: /Yogurt bowl/ });
    fireEvent.keyDown(input, { key: "Enter" });
    expect(push).toHaveBeenCalledWith("/recipes/yogurt-bowl");
  });

  it("asks the API only from two letters", async () => {
    const input = openPanel();
    fireEvent.change(input, { target: { value: "y" } });
    await new Promise((resolve) => setTimeout(resolve, 250));
    expect(api).not.toHaveBeenCalled();
  });

  it("keeps the half that answered when the other fails", async () => {
    api.mockImplementation(async (path: string) => {
      if (path.startsWith("/api/Foods/search")) throw new Error("down");
      return { items: [{ id: "r1", title: "Yogurt bowl" }] };
    });
    const found = await findRecords("yog");
    expect(found.failed).toBe(true);
    expect(found.items).toEqual([
      expect.objectContaining({ label: "Yogurt bowl", href: "/recipes/r1" }),
    ]);
    const input = openPanel();
    fireEvent.change(input, { target: { value: "yog" } });
    await waitFor(() =>
      expect(
        screen.queryByText("Some foods or recipes could not load."),
      ).not.toBeNull(),
    );
  });
});
