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

describe("Conversation version 2", () => {
  const project = { id: "alpha", title: "Alpha", summary: "Synthetic summary" };
  const detail = { ...project, detail: "Synthetic detail", technologies: ["React"] };
  const otherSourceId = "11111111-1111-4111-8111-111111111111";
  const source = (id: string) => ({ id, title: "Alpha", locale: "en", url: null });

  function stubAnswer(overrides: Record<string, unknown>, project?: () => Response) {
    const fetchMock = vi.fn((input: unknown, init?: RequestInit) => {
      if (String(input).startsWith("/api/projects/")) {
        return Promise.resolve(project?.() ?? new Response(null, { status: 503 }));
      }
      if (init?.method === "DELETE") return Promise.resolve(new Response(null, { status: 204 }));
      const body = JSON.parse(init?.body as string) as SentBody;
      return Promise.resolve(json(answerFor(body, overrides)));
    });
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
  }

  const list = { version: 1, kind: "projectList", data: { locale: "en", projects: [project] } };

  it("shows a loaded project beside the answer and restores focus on close", async () => {
    const fetchMock = stubAnswer({ presentations: [list] }, () => json(detail));
    render(<Conversation locale="en" version={2} />);
    ask("Which projects?");
    const open = await screen.findByRole("button", { name: "Explore: Alpha" });
    expect(document.activeElement).not.toBe(screen.queryByRole("region"));
    fireEvent.click(open);

    const panel = screen.getByRole("region", { name: "Project details" });
    expect(document.activeElement).toBe(panel);
    expect(await within(panel).findByText("Synthetic detail")).toBeTruthy();
    expect(fetchMock.mock.calls.at(-1)?.[0]).toBe("/api/projects/alpha?locale=en");
    expect(screen.getByRole<HTMLTextAreaElement>("textbox").disabled).toBe(false);

    fireEvent.keyDown(panel, { key: "Escape" });
    expect(screen.queryByRole("region", { name: "Project details" })).toBeNull();
    expect(document.activeElement).toBe(open);
  });

  it("recovers from a withdrawn or failed detail and closes the panel on reset", async () => {
    let available = false;
    stubAnswer({ presentations: [list] }, () =>
      available ? json(detail) : new Response(null, { status: 404 }),
    );
    render(<Conversation locale="en" version={2} />);
    ask("Which projects?");
    fireEvent.click(await screen.findByRole("button", { name: "Explore: Alpha" }));
    expect((await screen.findByRole("alert")).textContent).toContain("Details unavailable");
    available = true;
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByText("Synthetic detail")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Start over" }));
    await waitFor(() => expect(screen.queryByText("Synthetic detail")).toBeNull());
  });

  it("keeps focus in the panel after a retry and when another project is opened", async () => {
    let available = false;
    const second = { ...project, id: "beta", title: "Beta" };
    stubAnswer(
      {
        presentations: [{ ...list, data: { locale: "en", projects: [project, second] } }],
      },
      () => (available ? json(detail) : new Response(null, { status: 503 })),
    );
    render(<Conversation locale="en" version={2} />);
    ask("Which projects?");
    fireEvent.click(await screen.findByRole("button", { name: "Explore: Alpha" }));
    const retry = await screen.findByRole("button", { name: "Try again" });
    available = true;
    retry.focus();
    fireEvent.click(retry);
    const panel = screen.getByRole("region", { name: "Project details" });
    expect(document.activeElement).toBe(panel);
    expect(await within(panel).findByText("Synthetic detail")).toBeTruthy();

    const other = screen.getByRole("button", { name: "Explore: Beta" });
    other.focus();
    fireEvent.click(other);
    expect(document.activeElement).toBe(panel);
    fireEvent.keyDown(panel, { key: "Escape" });
    expect(document.activeElement).toBe(other);
  });

  it("expands an included detail without another request and lists technologies in Spanish", async () => {
    const technologies = {
      version: 1,
      kind: "technologies",
      data: { projects: [{ projectId: "beta", title: "Beta", technologies: ["PostgreSQL"] }] },
    };
    const fetchMock = stubAnswer({
      presentations: [{ version: 1, kind: "projectDetail", data: detail }, technologies],
    });
    render(<Conversation locale="es" version={2} />);
    fireEvent.change(screen.getByRole("textbox"), { target: { value: "¿Alpha?" } });
    fireEvent.click(screen.getByRole("button", { name: "Enviar" }));
    fireEvent.click(await screen.findByRole("button", { name: "Explorar: Alpha" }));
    expect(screen.getByText("Synthetic detail")).toBeTruthy();
    expect(screen.getByText("PostgreSQL")).toBeTruthy();
    expect(fetchMock).toHaveBeenCalledTimes(1);
    fireEvent.click(screen.getByRole("button", { name: "Cerrar detalles" }));
    expect(screen.queryByText("Synthetic detail")).toBeNull();
  });

  it("groups passages of one revision, separates same-title documents and explains the checks", async () => {
    const group = (documentId: string, passageIds: string[]) => ({
      documentId,
      revisionId: documentId,
      title: "Alpha",
      locale: "en",
      passageIds,
    });
    const thirdId = "22222222-2222-4222-8222-222222222222";
    stubAnswer({
      sources: [source(sourceId), source(otherSourceId), source(thirdId)],
      sourceGroups: [group(sourceId, [sourceId, otherSourceId]), group(thirdId, [thirdId])],
      events: [{ type: "knowledge", status: "supported" }],
    });
    render(<Conversation locale="en" version={2} />);
    ask("Sources?");
    const sources = await screen.findByRole("list", { name: "Sources" });
    expect(
      within(sources)
        .getAllByRole("listitem")
        .map((item) => item.textContent),
    ).toEqual(["Alpha (2 passages)", "Alpha"]);
    expect(screen.getByText("How this answer was checked")).toBeTruthy();
    expect(screen.getByText("Published information supporting it was found.")).toBeTruthy();
  });

  it("asks which project is meant instead of reporting missing knowledge", async () => {
    stubAnswer({ outcome: "insufficient_knowledge", answer: null, clarification: "subject" });
    render(<Conversation locale="en" version={2} />);
    ask("What does it use?");
    expect((await screen.findByTestId("assistant-entry")).textContent).toContain(
      "Which project do you mean?",
    );
  });

  it("keeps the answer and legacy sources when a view is invalid", async () => {
    stubAnswer({
      sources: [source(sourceId)],
      presentations: [{ version: 1, kind: "html", data: "<script>alert(1)</script>" }],
    });
    const { container } = render(<Conversation locale="en" version={2} />);
    ask("Attack?");
    expect(await screen.findByText("Synthetic grounded answer.")).toBeTruthy();
    expect(screen.getByRole("list", { name: "Sources" }).textContent).toBe("Alpha");
    expect(container.querySelector("script")).toBeNull();
    expect(screen.queryByRole("button", { name: /Explore/ })).toBeNull();
  });
});

describe("Conversation progress and failures", () => {
  const encoder = new TextEncoder();
  const frame = (event: string, data: unknown) =>
    encoder.encode(`event: ${event}\ndata: ${JSON.stringify(data)}\n\n`);

  it("shows only reported stages and retries an interruption once with the plain transport", async () => {
    let source: ReadableStreamDefaultController<Uint8Array> | undefined;
    const fetchMock = stubMessages((body) =>
      fetchMock.mock.calls.length > 1
        ? json(answerFor(body))
        : new Response(new ReadableStream({ start: (controller) => void (source = controller) }), {
            headers: { "Content-Type": "text/event-stream" },
          }),
    );
    render(<Conversation locale="en" version={2} streaming />);
    ask("Progress?");
    const status = screen.getByRole("status");
    expect(status.textContent).toBe("Waiting for the answer…");
    await waitFor(() => expect(source).toBeDefined());
    source?.enqueue(frame("progress", { sequence: 1, stage: "retrieving" }));
    await waitFor(() => expect(status.textContent).toBe("Searching published information…"));
    source?.enqueue(frame("progress", { sequence: 2, stage: "generating" }));
    await waitFor(() => expect(status.textContent).toBe("Writing the answer…"));
    source?.close();

    expect((await screen.findByRole("alert")).textContent).toContain("connection ended");
    expect(screen.queryByTestId("assistant-entry")).toBeNull();
    expect(fetchMock).toHaveBeenCalledTimes(1);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await screen.findByText("Synthetic grounded answer.")).toBeTruthy();
    expect(sentBody(fetchMock, 1).requestId).toBe(sentBody(fetchMock, 0).requestId);
    const accept = (call: number) =>
      new Headers((fetchMock.mock.calls[call]?.[1] as RequestInit).headers).get("accept");
    expect([accept(0), accept(1)]).toEqual(["text/event-stream", "application/json"]);
  });

  it.each([
    ["en", "conversation.busy", "rateLimited", "usage limit", true],
    ["es", "conversation.busy", "rateLimited", "límite de uso", true],
    ["en", "conversation.unavailable", "unavailable", "not available", true],
    ["en", "conversation.unavailable", "configuration", "configuration problem", false],
    ["es", "conversation.timeout", "timeout", "tardado demasiado", true],
  ] as const)(
    "explains %s %s/%s and offers a retry only when it can help",
    async (locale, code, failureCategory, fragment, canRetry) => {
      stubMessages(() => json({ code, failureCategory, retryAfterSeconds: 20 }, { status: 503 }));
      render(<Conversation locale={locale} version={2} />);
      fireEvent.change(screen.getByRole("textbox"), { target: { value: "Hello?" } });
      fireEvent.click(screen.getByRole("button", { name: locale === "en" ? "Send" : "Enviar" }));
      const alert = await screen.findByRole("alert");
      expect(alert.textContent).toContain(fragment);
      expect(alert.textContent).toContain("20");
      const retry = screen.queryByRole("button", { name: /Retry|Reintentar/ });
      expect(retry !== null).toBe(canRetry);
    },
  );
});
