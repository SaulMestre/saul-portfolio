import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { Conversation } from "./conversation";

const conversationId = "c1fd117d-1c96-4224-9f31-b552541ab0e8";
const sourceId = "41bfbb03-0d0a-4a56-a0cf-31a66b08f04b";

type SentBody = {
  requestId: string;
  conversationId: string | null;
  locale: string;
  message: string;
};

function answerFor(body: SentBody, overrides: Record<string, unknown> = {}) {
  return {
    conversationId,
    requestId: body.requestId,
    outcome: "supported",
    answer: "Synthetic grounded answer.",
    sources: [],
    events: [{ type: "response", status: "completed" }],
    ...overrides,
  };
}

function json(body: unknown, init?: ResponseInit) {
  return new Response(JSON.stringify(body), {
    headers: { "Content-Type": "application/json" },
    ...init,
  });
}

function sentBody(fetchMock: ReturnType<typeof vi.fn>, call: number): SentBody {
  const init = fetchMock.mock.calls[call]?.[1] as RequestInit;
  return JSON.parse(init.body as string) as SentBody;
}

function stubMessages(handler: (body: SentBody) => Response | Promise<Response>) {
  const fetchMock = vi.fn((input: unknown, init?: RequestInit) => {
    if (init?.method === "DELETE") return Promise.resolve(new Response(null, { status: 204 }));
    return Promise.resolve(handler(JSON.parse(init?.body as string) as SentBody));
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

function ask(text: string, label = "What would you like to know about me?") {
  fireEvent.change(screen.getByRole("textbox", { name: label }), { target: { value: text } });
  fireEvent.click(screen.getByRole("button", { name: "Send" }));
}

beforeEach(() => {
  Element.prototype.scrollIntoView = vi.fn();
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("Conversation", () => {
  it("renders a labelled form and blocks blank submissions", () => {
    const fetchMock = stubMessages((body) => json(answerFor(body)));
    render(<Conversation locale="en" />);
    const field = screen.getByRole<HTMLTextAreaElement>("textbox", {
      name: "What would you like to know about me?",
    });
    expect(field.maxLength).toBe(1000);
    const send = screen.getByRole<HTMLButtonElement>("button", { name: "Send" });
    expect(send.disabled).toBe(true);
    fireEvent.change(field, { target: { value: "   " } });
    expect(send.disabled).toBe(true);
    expect(screen.queryByRole("button", { name: "Start over" })).toBeNull();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("submits a question, shows transient history and sends follow-ups in the same session", async () => {
    const fetchMock = stubMessages((body) =>
      json(answerFor(body, { answer: `Answer to: ${body.message}` })),
    );
    render(<Conversation locale="en" />);

    ask("First question?");
    expect(await screen.findByText("Answer to: First question?")).toBeTruthy();
    expect(screen.getByText("First question?")).toBeTruthy();
    expect(screen.getByRole<HTMLTextAreaElement>("textbox").value).toBe("");
    expect(sentBody(fetchMock, 0)).toMatchObject({
      conversationId: null,
      locale: "en",
      message: "First question?",
    });

    ask("Follow-up?");
    expect(await screen.findByText("Answer to: Follow-up?")).toBeTruthy();
    const second = sentBody(fetchMock, 1);
    expect(second.conversationId).toBe(conversationId);
    expect(second.requestId).not.toBe(sentBody(fetchMock, 0).requestId);
    expect(within(screen.getByRole("log")).getAllByRole("listitem")).toHaveLength(4);
  });

  it("announces progress, cancels an in-flight request and retries with the same request id", async () => {
    let pendingBody: SentBody | null = null;
    const fetchMock = vi.fn((_input: unknown, init?: RequestInit) => {
      const body = JSON.parse(init?.body as string) as SentBody;
      if (fetchMock.mock.calls.length > 1) return Promise.resolve(json(answerFor(body)));
      pendingBody = body;
      return new Promise<Response>((_resolve, reject) => {
        init?.signal?.addEventListener("abort", () =>
          reject(new DOMException("aborted", "AbortError")),
        );
      });
    });
    vi.stubGlobal("fetch", fetchMock);
    render(<Conversation locale="en" />);

    ask("Slow question?");
    const status = screen.getByRole("status");
    expect(status.textContent).toContain("Waiting for the answer");
    expect(screen.getByRole<HTMLTextAreaElement>("textbox").disabled).toBe(true);
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(status.textContent).toContain("cancelled"));
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await screen.findByText("Synthetic grounded answer.")).toBeTruthy();
    expect(sentBody(fetchMock as ReturnType<typeof vi.fn>, 1).requestId).toBe(
      (pendingBody as SentBody | null)?.requestId,
    );
    expect(screen.getAllByText("Slow question?")).toHaveLength(1);
  });

  it("shows localized busy guidance with the suggested wait and allows a manual retry", async () => {
    const fetchMock = stubMessages((body) =>
      fetchMock.mock.calls.length === 1
        ? json({ code: "conversation.busy" }, { status: 503, headers: { "Retry-After": "7" } })
        : json(answerFor(body)),
    );
    render(<Conversation locale="en" />);
    ask("Busy question?");
    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toContain("busy");
    expect(alert.textContent).toContain("7 seconds");
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await screen.findByText("Synthetic grounded answer.")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(sentBody(fetchMock, 1).requestId).toBe(sentBody(fetchMock, 0).requestId);
  });

  it("clears the expired session and retries as a new conversation", async () => {
    const fetchMock = stubMessages((body) => {
      const call = fetchMock.mock.calls.length;
      if (call === 2) return json({ code: "conversation.session_expired" }, { status: 404 });
      return json(answerFor(body));
    });
    render(<Conversation locale="en" />);
    ask("One?");
    await screen.findByText("Synthetic grounded answer.");
    ask("Two?");
    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toContain("expired");
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(3));
    const retried = sentBody(fetchMock, 2);
    expect(retried.conversationId).toBeNull();
    expect(retried.requestId).not.toBe(sentBody(fetchMock, 1).requestId);
    expect(retried.message).toBe("Two?");
  });

  it("resets the server session and local history", async () => {
    const fetchMock = stubMessages((body) => json(answerFor(body)));
    render(<Conversation locale="en" />);
    ask("Remember me?");
    await screen.findByText("Synthetic grounded answer.");
    fireEvent.click(screen.getByRole("button", { name: "Start over" }));
    await waitFor(() => expect(screen.queryByText("Synthetic grounded answer.")).toBeNull());
    const deleteCall = fetchMock.mock.calls.find(([, init]) => init?.method === "DELETE");
    expect(deleteCall?.[0]).toBe(`/api/conversations/${conversationId}`);
    expect(screen.getByRole("status").textContent).toContain("Conversation cleared");
    ask("Fresh?");
    await screen.findByText("Synthetic grounded answer.");
    expect(sentBody(fetchMock, fetchMock.mock.calls.length - 1).conversationId).toBeNull();
  });

  it.each([
    ["insufficient_knowledge", "published information"],
    ["out_of_scope", "outside"],
    ["restricted", "cannot help"],
    ["unavailable", "not available"],
  ])("renders localized copy for the %s outcome", async (outcome, fragment) => {
    stubMessages((body) =>
      json(
        answerFor(body, { outcome, answer: null, events: [{ type: "scope", status: "in_scope" }] }),
      ),
    );
    render(<Conversation locale="en" />);
    ask("Anything?");
    const entry = await screen.findByTestId("assistant-entry");
    expect(entry.textContent).toContain(fragment);
    expect(entry.getAttribute("data-outcome")).toBe(outcome);
  });

  it.each([
    ["message_too_large", 413, "too long"],
    ["invalid_request", 400, "could not be sent"],
    ["request_in_progress", 409, "still being processed"],
    ["rate_limited", 429, "too many"],
    ["unavailable", 503, "not available"],
    ["timeout", 504, "took too long"],
  ])("shows localized copy for %s without raw server text", async (code, status, fragment) => {
    stubMessages(() =>
      json({ code: `conversation.${code}`, detail: "RAW-PROVIDER-DETAIL" }, { status }),
    );
    render(<Conversation locale="en" />);
    ask("Hello?");
    const alert = await screen.findByRole("alert");
    expect(alert.textContent?.toLowerCase()).toContain(fragment);
    expect(document.body.textContent).not.toContain("RAW-PROVIDER-DETAIL");
  });

  it("renders hostile answers and titles as inert text and only safe links as links", async () => {
    const hostile = `<img src=x onerror="alert(1)"><script>alert(2)</script> [link](javascript:alert(3))`;
    stubMessages((body) =>
      json(
        answerFor(body, {
          answer: hostile,
          sources: [
            { id: sourceId, title: "<b>Bold</b> title", locale: "en", url: null },
            {
              id: "11111111-1111-4111-8111-111111111111",
              title: "Unsafe",
              locale: "en",
              url: "javascript:alert(1)",
            },
            {
              id: "22222222-2222-4222-8222-222222222222",
              title: "External",
              locale: "en",
              url: "https://example.test/page",
            },
            {
              id: "33333333-3333-4333-8333-333333333333",
              title: "Local",
              locale: "es",
              url: "/projects/synthetic",
            },
          ],
        }),
      ),
    );
    const { container } = render(<Conversation locale="en" />);
    ask("Attack?");
    await screen.findByText(hostile);
    expect(container.querySelector("img, script, b")).toBeNull();
    expect(screen.getByText("<b>Bold</b> title")).toBeTruthy();
    expect(screen.queryByRole("link", { name: "<b>Bold</b> title" })).toBeNull();
    expect(screen.queryByRole("link", { name: /Unsafe/ })).toBeNull();
    expect(screen.getByText("Unsafe")).toBeTruthy();
    const external = screen.getByRole("link", { name: "External" });
    expect(external.getAttribute("href")).toBe("https://example.test/page");
    expect(external.getAttribute("rel")).toBe("noopener noreferrer nofollow");
    expect(screen.getByRole("link", { name: "Local" }).getAttribute("href")).toBe(
      "/projects/synthetic",
    );
    expect(screen.getByRole("list", { name: "Sources" })).toBeTruthy();
  });

  it("offers suggested questions that fill the field without sending", () => {
    const fetchMock = stubMessages((body) => json(answerFor(body)));
    render(<Conversation locale="en" />);
    const group = screen.getByRole("group", { name: "Suggested questions" });
    fireEvent.click(within(group).getAllByRole("button")[0] as HTMLElement);
    expect(screen.getByRole<HTMLTextAreaElement>("textbox").value).toBe("What have you built?");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("localizes the interface in Spanish", async () => {
    const fetchMock = stubMessages((body) => json(answerFor(body)));
    render(<Conversation locale="es" />);
    fireEvent.change(screen.getByRole("textbox", { name: "¿Qué quieres saber sobre mí?" }), {
      target: { value: "¿Hola?" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Enviar" }));
    await screen.findByText("Synthetic grounded answer.");
    expect(sentBody(fetchMock, 0).locale).toBe("es");
    expect(screen.getByRole("button", { name: "Empezar de nuevo" })).toBeTruthy();
  });
});
