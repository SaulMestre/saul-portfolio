"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { Button } from "../../components/ui/button";
import { messages, type Locale } from "../../localization/messages";
import type { ProjectDetail } from "../projects/project-contract";
import { useProjectDetail } from "../projects/use-project-detail";
import { ConversationAnswer } from "./conversation-answer";
import {
  resetConversation,
  sendConversationMessage,
  type VisibleFailure,
} from "./conversation-api";
import { ConversationDetailPanel } from "./conversation-presentation";
import {
  maximumMessageLength,
  type ConversationResponse,
  type ConversationStage,
  type ConversationVersion,
} from "./conversation-schema";
import { loadProjectDetail } from "./project-detail-api";

type Entry =
  | { id: string; role: "user"; text: string }
  | { id: string; role: "assistant"; response: ConversationResponse };

type PendingRequest = { requestId: string; message: string };

type Phase =
  | { kind: "idle" }
  | { kind: "sending"; stage: ConversationStage | null }
  | { kind: "cancelled" }
  | { kind: "cleared" }
  | { kind: "failed"; failure: VisibleFailure; retryAfterSeconds: number | null };

// Repeating these requests unchanged cannot succeed.
const permanentFailures: readonly VisibleFailure[] = [
  "configuration",
  "invalid_request",
  "message_too_large",
];

type ConversationProps = { locale: Locale; version?: ConversationVersion; streaming?: boolean };

export function Conversation({ locale, version = 1, streaming = false }: ConversationProps) {
  const copy = messages[locale];
  const [entries, setEntries] = useState<readonly Entry[]>([]);
  const [conversationId, setConversationId] = useState<string | null>(null);
  const [draft, setDraft] = useState("");
  const [phase, setPhase] = useState<Phase>({ kind: "idle" });
  const [pending, setPending] = useState<PendingRequest | null>(null);
  const controllerRef = useRef<AbortController | null>(null);
  const fieldRef = useRef<HTMLTextAreaElement | null>(null);
  const panelTriggerRef = useRef<HTMLElement | null>(null);
  const detail = useProjectDetail(loadProjectDetail, locale);

  useEffect(() => {
    return () => {
      controllerRef.current?.abort();
      controllerRef.current = null;
    };
  }, []);

  const sending = phase.kind === "sending";
  const canSubmit = !sending && draft.trim().length > 0;
  const canRetry =
    phase.kind === "cancelled" ||
    (phase.kind === "failed" && !permanentFailures.includes(phase.failure));

  async function send(request: PendingRequest, stream: boolean) {
    const controller = new AbortController();
    controllerRef.current = controller;
    setPending(request);
    setPhase({ kind: "sending", stage: null });
    const onStage = (stage: ConversationStage) => {
      if (controllerRef.current === controller) setPhase({ kind: "sending", stage });
    };

    const result = await sendConversationMessage(
      { requestId: request.requestId, conversationId, locale, message: request.message },
      controller.signal,
      { version, onStage: stream ? onStage : undefined },
    );
    if (controllerRef.current !== controller) return;
    controllerRef.current = null;

    if (result.ok) {
      setConversationId(result.response.conversationId);
      setEntries((current) => [
        ...current,
        { id: crypto.randomUUID(), role: "assistant", response: result.response },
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
    void send({ requestId: crypto.randomUUID(), message }, streaming);
  }

  function retry() {
    if (!pending || sending) return;
    const expired = phase.kind === "failed" && phase.failure === "session_expired";
    // A manual retry uses the plain transport, which also works where an intermediary breaks streaming.
    const requestId = expired ? crypto.randomUUID() : pending.requestId;
    void send({ requestId, message: pending.message }, false);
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
    detail.close();
    if (previous) await resetConversation(previous);
  }

  function suggest(question: string) {
    setDraft(question);
    fieldRef.current?.focus();
  }

  function openProject(id: string, trigger: HTMLElement) {
    panelTriggerRef.current = trigger;
    void detail.open(id);
  }

  function showProject(project: ProjectDetail, trigger: HTMLElement) {
    panelTriggerRef.current = trigger;
    detail.show(project);
  }

  function closePanel() {
    detail.close();
    const trigger = panelTriggerRef.current;
    (trigger?.isConnected ? trigger : fieldRef.current)?.focus();
  }

  return (
    <div
      className="conversation"
      data-panel={detail.state.status === "closed" ? undefined : "open"}
    >
      <div role="log" aria-label={copy.conversationHistoryLabel} className="conversation-log">
        {entries.length > 0 && (
          <ol className="conversation-entries">
            {entries.map((entry) => (
              <li
                key={entry.id}
                className="conversation-entry"
                data-role={entry.role}
                data-testid={entry.role === "assistant" ? "assistant-entry" : undefined}
                data-outcome={entry.role === "assistant" ? entry.response.outcome : undefined}
              >
                <strong className="conversation-speaker">
                  {entry.role === "user" ? copy.conversationYou : copy.conversationAssistant}
                </strong>
                {entry.role === "user" ? (
                  <p className="conversation-text">{entry.text}</p>
                ) : (
                  <ConversationAnswer
                    locale={locale}
                    response={entry.response}
                    onOpen={openProject}
                    onShow={showProject}
                  />
                )}
              </li>
            ))}
          </ol>
        )}
      </div>

      {detail.state.status !== "closed" && (
        <ConversationDetailPanel
          locale={locale}
          state={detail.state}
          openings={detail.openings}
          onRetry={(id) => void detail.open(id)}
          onClose={closePanel}
        />
      )}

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
          {canRetry && pending && (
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
        {phase.kind === "sending" &&
          (phase.stage ? copy.conversationStages[phase.stage] : copy.conversationSending)}
        {phase.kind === "cancelled" && copy.conversationCancelled}
        {phase.kind === "cleared" && copy.conversationResetDone}
      </p>
      {phase.kind === "failed" && (
        <p role="alert" className="conversation-error">
          {copy.conversationFailures[phase.failure]}
          {phase.retryAfterSeconds !== null && <> {busyRetry(copy, phase.retryAfterSeconds)}</>}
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
