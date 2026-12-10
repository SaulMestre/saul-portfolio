import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { AdminSessionProvider, useAdminSession } from "./admin-session-context";

function SessionValue() {
  const session = useAdminSession();
  return <p>{`${session.locale}:${session.apiBaseUrl}`}</p>;
}

afterEach(cleanup);

describe("admin session context", () => {
  it("provides the backend session configuration to protected features", () => {
    render(
      <AdminSessionProvider
        value={{
          apiBaseUrl: "http://127.0.0.1:5080",
          locale: "es",
          requestToken: "synthetic-token",
        }}
      >
        <SessionValue />
      </AdminSessionProvider>,
    );

    expect(screen.getByText("es:http://127.0.0.1:5080")).toBeTruthy();
  });

  it("rejects use outside the protected administration shell", () => {
    expect(() => render(<SessionValue />)).toThrow("Admin session context is required.");
  });
});
