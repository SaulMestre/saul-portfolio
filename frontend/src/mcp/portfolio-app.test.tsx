import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { PortfolioApp } from "./portfolio-app";

type ToolResult = { structuredContent?: unknown; isError?: boolean };
const bridge = vi.hoisted(() => ({
  app: {
    ontoolresult: undefined as ((result: ToolResult) => void) | undefined,
    ontoolcancelled: undefined as (() => void) | undefined,
    callServerTool: vi.fn(),
    getHostContext: () => undefined,
  },
  connected: true,
  error: undefined as Error | undefined,
}));
vi.mock("@modelcontextprotocol/ext-apps/react", () => ({
  useApp: (options: { onAppCreated: (app: typeof bridge.app) => void }) => {
    options.onAppCreated(bridge.app);
    return { app: bridge.app, isConnected: bridge.connected, error: bridge.error };
  },
  useHostStyleVariables: vi.fn(),
}));
const summary = { id: "sample", title: "Sample", summary: "Summary" };
const list = { locale: "en", projects: [summary] };
beforeEach(() => {
  bridge.connected = true;
  bridge.error = undefined;
  bridge.app.callServerTool.mockReset();
});
afterEach(cleanup);

function receive(result: ToolResult) {
  act(() => bridge.app.ontoolresult?.(result));
}

describe("PortfolioApp", () => {
  it("waits for the host, validates its result and invokes the detail tool", async () => {
    render(<PortfolioApp />);
    expect(screen.getByRole("status")).toBeTruthy();
    receive({ structuredContent: list });
    bridge.app.callServerTool.mockResolvedValueOnce({
      structuredContent: { ...summary, detail: "Details from host", technologies: ["React"] },
    });
    fireEvent.click(screen.getByRole("button", { name: "Explore: Sample" }));
    expect(await screen.findByText("Details from host")).toBeTruthy();
    expect(bridge.app.callServerTool).toHaveBeenCalledWith({
      name: "get_project_details",
      arguments: { project_id: "sample", locale: "en" },
    });
    receive({ structuredContent: list });
    expect(screen.queryByText("Details from host")).toBeNull();
    bridge.app.callServerTool.mockResolvedValueOnce({ isError: true });
    fireEvent.click(screen.getByRole("button", { name: "Explore: Sample" }));
    expect(await screen.findByRole("alert")).toBeTruthy();
  });

  it("handles invalid results, cancellation and connection failures", () => {
    const { rerender } = render(<PortfolioApp />);
    receive({ structuredContent: {} });
    expect(screen.getByRole("alert")).toBeTruthy();
    receive({ structuredContent: list });
    act(() => bridge.app.ontoolcancelled?.());
    expect(screen.getByRole("alert")).toBeTruthy();
    receive({ structuredContent: list, isError: true });
    expect(screen.getByRole("alert")).toBeTruthy();
    receive({ structuredContent: list });
    bridge.connected = false;
    rerender(<PortfolioApp />);
    expect(screen.getByRole("status")).toBeTruthy();
    bridge.error = new Error("Unavailable");
    rerender(<PortfolioApp />);
    expect(screen.getByRole("alert")).toBeTruthy();
  });
});
