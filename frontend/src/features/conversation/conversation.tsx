"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { Button } from "../../components/ui/button";
import { messages, type Locale } from "../../localization/messages";
import { resetConversation, sendConversationMessage } from "./conversation-api";
import {
  isSafeCitationUrl,
  maximumMessageLength,
  type ConversationFailure,
  type ConversationOutcome,
  type ConversationSource,
} from "./conversation-schema";

type Entry =
  | { id: string; role: "user"; text: string }
  | {
      id: string;
      role: "assistant";
      outcome: ConversationOutcome;
      answer: string | null;
      sources: readonly ConversationSource[];
    };

type PendingRequest = { requestId: string; message: string };

type Phase =
  | { kind: "idle" }
  | { kind: "sending" }
  | { kind: "cancelled" }
  | { kind: "cleared" }
  | { kind: "failed"; failure: ConversationFailure; retryAfterSeconds: number | null };

export function Conversation({ locale }: { locale: Locale }) {
  const copy = messages[locale];
  const [entries, setEntries] = useState<readonly Entry[]>([]);
  const [conversationId, setConversationId] = useState<string | null>(null);
  const [draft, setDraft] = useState("");
  const [phase, setPhase] = useState<Phase>({ kind: "idle" });
  const [pending, setPending] = useState<PendingRequest | null>(null);
  const controllerRef = useRef<AbortController | null>(null);
  const fieldRef = useRef<HTMLTextAreaElement | null>(null);

  useEffect(() => {
    return () => {
      controllerRef.current?.abort();
      controllerRef.current = null;
    };
  }, []);

  const sending = phase.kind === "sending";
  const canSubmit = !sending && draft.trim().length > 0;

  async function send(request: PendingRequest) {
    const controller = new AbortController();
    controllerRef.current = controller;
    setPending(request);
    setPhase({ kind: "sending" });

    const result = await sendConversationMessage(
      { requestId: request.requestId, conversationId, locale, message: request.message },
      controller.signal,
    );
    if (controllerRef.current !== controller) return;
    controllerRef.current = null;

    if (result.ok) {
      setConversationId(result.response.conversationId);
      setEntries((current) => [
        ...current,
        {
          id: crypto.randomUUID(),
          role: "assistant",
          outcome: result.response.outcome,
          answer: result.response.answer,
          sources: result.response.sources,
        },
      ]);
      setPending(null);
      setPhase({ kind: "idle" });
    } else if (result.failure === "cancelled") {
      setPhase({ kind: "cancelled" });
    } else {
      if (result.failure === "session_expired") setConversationId(null);
      setPhase({
        kind: "failed",
        failure: result.failure,
        retryAfterSeconds: result.retryAfterSeconds,
      });
    }
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!canSubmit) return;
    const message = draft.trim();
    setEntries((current) => [...current, { id: crypto.randomUUID(), role: "user", text: message }]);
    setDraft("");
    void send({ requestId: crypto.randomUUID(), message });
  }

  function retry() {
    if (!pending || sending) return;
    const expired = phase.kind === "failed" && phase.failure === "session_expired";
    void send({
      requestId: expired ? crypto.randomUUID() : pending.requestId,
      message: pending.message,
    });
  }

  function cancel() {
    controllerRef.current?.abort();
  }

  async function reset() {
    controllerRef.current?.abort();
    controllerRef.current = null;
    const previous = conversationId;
    setEntries([]);
    setConversationId(null);
    setPending(null);
    setDraft("");
    setPhase({ kind: "cleared" });
    if (previous) await resetConversation(previous);
  }

  function suggest(question: string) {
    setDraft(question);
    fieldRef.current?.focus();
  }

  return (
    <div className="conversation">
      <div role="log" aria-label={copy.conversationHistoryLabel} className="conversation-log">
        {entries.length > 0 && (
          <ol className="conversation-entries">
            {entries.map((entry) => (
              <li
                key={entry.id}
                className="conversation-entry"
                data-role={entry.role}
                data-testid={entry.role === "assistant" ? "assistant-entry" : undefined}
                data-outcome={entry.role === "assistant" ? entry.outcome : undefined}
              >
                <strong className="conversation-speaker">
                  {entry.role === "user" ? copy.conversationYou : copy.conversationAssistant}
                </strong>
                {entry.role === "user" ? (
                  <p className="conversation-text">{entry.text}</p>
                ) : (
                  <>
                    <p className="conversation-text">
                      {entry.outcome === "supported"
                        ? entry.answer
                        : copy.conversationOutcomes[entry.outcome]}
                    </p>
                    {entry.sources.length > 0 && (
                      <ul
                        aria-label={copy.conversationSourcesLabel}
                        className="conversation-sources"
                      >
                        {entry.sources.map((source) => (
                          <li key={source.id}>
                            {isSafeCitationUrl(source.url) ? (
                              <a href={source.url} rel="noopener noreferrer nofollow">
                                {source.title}
                              </a>
                            ) : (
                              source.title
                            )}
                          </li>
                        ))}
                      </ul>
                    )}
                  </>
                )}
              </li>
            ))}
          </ol>
        )}
      </div>

      <form className="conversation-form" onSubmit={submit}>
        <label className="sr-only" htmlFor="portfolio-question">
          {copy.questionLabel}
        </label>
        <textarea
          ref={fieldRef}
          id="portfolio-question"
          className="conversation-field"
          rows={2}
          maxLength={maximumMessageLength}
          placeholder={copy.questionLabel}
          value={draft}
          disabled={sending}
          onChange={(event) => setDraft(event.target.value)}
        />
        <div className="conversation-actions">
          <Button type="submit" disabled={!canSubmit} isLoading={sending}>
            {copy.conversationSend}
          </Button>
          {sending && (
            <Button variant="outline" onClick={cancel}>
              {copy.conversationCancel}
            </Button>
          )}
          {(phase.kind === "failed" || phase.kind === "cancelled") && pending && (
            <Button variant="secondary" onClick={retry}>
              {copy.conversationRetry}
            </Button>
          )}
          {(entries.length > 0 || conversationId !== null) && (
            <Button variant="ghost" onClick={() => void reset()}>
              {copy.conversationReset}
            </Button>
          )}
        </div>
      </form>

      <p role="status" className="conversation-status">
        {phase.kind === "sending" && copy.conversationSending}
        {phase.kind === "cancelled" && copy.conversationCancelled}
        {phase.kind === "cleared" && copy.conversationResetDone}
      </p>
      {phase.kind === "failed" && (
        <p role="alert" className="conversation-error">
          {copy.conversationFailures[phase.failure]}
          {phase.failure === "busy" && phase.retryAfterSeconds !== null && (
            <> {busyRetry(copy, phase.retryAfterSeconds)}</>
          )}
        </p>
      )}

      {entries.length === 0 && (
        <div
          role="group"
          aria-label={copy.conversationSuggestionsLabel}
          className="conversation-suggestions"
        >
          {copy.questionExamples.map((example) => (
            <button
              key={example}
              type="button"
              className="portfolio-status conversation-suggestion"
              disabled={sending}
              onClick={() => suggest(example)}
            >
              {example}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}

function busyRetry(copy: (typeof messages)[Locale], seconds: number): string {
  return seconds === 1
    ? copy.conversationBusyRetryOne
    : copy.conversationBusyRetry.replace("{seconds}", String(seconds));
}
