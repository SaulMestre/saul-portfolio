import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { QuestionEntry } from "./question-entry";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function stubStatus(response: Response | Error) {
  const fetchMock = vi.fn<typeof fetch>(() =>
    response instanceof Response ? Promise.resolve(response) : Promise.reject(response),
  );
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const copy = {
  es: {
    label: "¿Qué quieres saber sobre mí?",
    unavailable: "El asistente todavía no está disponible.",
    checking: "Comprobando la disponibilidad del asistente…",
    example: "¿Qué proyectos has creado?",
  },
  en: {
    label: "What would you like to know about me?",
    unavailable: "The assistant is not available yet.",
    checking: "Checking assistant availability…",
    example: "What have you built?",
  },
} as const;

describe("QuestionEntry", () => {
  it.each(["es", "en"] as const)(
    "explains unavailability in %s without collecting or sending questions",
    async (locale) => {
      const fetchMock = stubStatus(Response.json({ available: false }));
      const { container } = render(<QuestionEntry locale={locale} />);
      const text = copy[locale];
      await screen.findByText(text.unavailable);
      const field = screen.getByRole<HTMLTextAreaElement>("textbox", { name: text.label });
      expect(field.disabled).toBe(true);
      expect(field.value).toBe("");
      expect(screen.getByText(text.unavailable).id).toBe(field.getAttribute("aria-describedby"));
      expect(container.querySelector("form")).toBeNull();
      expect(screen.queryByRole("button")).toBeNull();
      expect(screen.getByText(text.example)).toBeTruthy();
      expect(fetchMock).toHaveBeenCalledTimes(1);
      expect(fetchMock.mock.calls[0]?.[0]).toBe("/api/conversations/status");
    },
  );

  it("stays disabled and truthful while availability is being checked", () => {
    stubStatus(new Response(null, { status: 503 }));
    render(<QuestionEntry locale="en" />);
    expect(screen.getByRole<HTMLTextAreaElement>("textbox").disabled).toBe(true);
    expect(screen.getByRole("status").textContent).toBe(copy.en.checking);
    expect(screen.queryByRole("button")).toBeNull();
  });

  it("stays unavailable when the status check fails", async () => {
    stubStatus(new TypeError("offline"));
    render(<QuestionEntry locale="es" />);
    await screen.findByText(copy.es.unavailable);
    expect(screen.getByRole<HTMLTextAreaElement>("textbox").disabled).toBe(true);
  });

  it.each(["es", "en"] as const)(
    "enables the conversation in %s when available",
    async (locale) => {
      stubStatus(Response.json({ available: true }));
      render(<QuestionEntry locale={locale} />);
      const field = await waitFor(() => {
        const textbox = screen.getByRole<HTMLTextAreaElement>("textbox", {
          name: copy[locale].label,
        });
        expect(textbox.disabled).toBe(false);
        return textbox;
      });
      expect(field.closest("form")).not.toBeNull();
      expect(screen.queryByText(copy[locale].unavailable)).toBeNull();
      fireEvent.click(screen.getByRole("button", { name: copy[locale].example }));
      expect(field.value).toBe(copy[locale].example);
    },
  );

  it("aborts the status check when unmounted", () => {
    const fetchMock = stubStatus(Response.json({ available: true }));
    const { unmount } = render(<QuestionEntry locale="en" />);
    unmount();
    expect((fetchMock.mock.calls[0]?.[1] as RequestInit).signal?.aborted).toBe(true);
  });
});
