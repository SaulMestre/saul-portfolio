import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { QuestionEntry } from "./question-entry";

afterEach(cleanup);

describe("QuestionEntry", () => {
  it.each([
    ["es", "¿Qué quieres saber sobre mí?", "El asistente todavía no está disponible."],
    ["en", "What would you like to know about me?", "The assistant is not available yet."],
  ] as const)(
    "explains unavailability in %s without collecting questions",
    (locale, label, explanation) => {
      const { container } = render(<QuestionEntry locale={locale} />);
      const field = screen.getByRole<HTMLTextAreaElement>("textbox", { name: label });
      expect(field.disabled).toBe(true);
      expect(field.value).toBe("");
      expect(screen.getByText(explanation).id).toBe(field.getAttribute("aria-describedby"));
      expect(container.querySelector("form")).toBeNull();
      expect(screen.queryByRole("button")).toBeNull();
    },
  );
});
