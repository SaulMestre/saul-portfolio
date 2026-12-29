"use client";

import { useEffect, useState } from "react";
import { Card } from "../../components/ui/card";
import { messages, type Locale } from "../../localization/messages";
import { Conversation } from "../conversation/conversation";
import {
  getConversationCapabilities,
  type ConversationCapabilities,
} from "../conversation/conversation-api";

export function QuestionEntry({ locale }: { locale: Locale }) {
  const copy = messages[locale];
  const [capabilities, setCapabilities] = useState<ConversationCapabilities | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    void getConversationCapabilities(controller.signal).then((result) => {
      if (!controller.signal.aborted) setCapabilities(result);
    });
    return () => controller.abort();
  }, []);

  return (
    <section id="ask" aria-labelledby="ask-heading" className="portfolio-question">
      <Card>
        <div className="flex items-center gap-3">
          <span className="portfolio-assistant-mark" aria-hidden="true">
            sm.
          </span>
          <div>
            <h2 id="ask-heading" className="text-2xl font-semibold">
              {copy.homeHeading}
            </h2>
            <p className="text-sm text-ink-muted">{copy.assistantLabel}</p>
          </div>
        </div>
        {capabilities?.available ? (
          <Conversation
            locale={locale}
            version={capabilities.version}
            streaming={capabilities.streaming}
          />
        ) : (
          <>
            <label className="sr-only" htmlFor="portfolio-question">
              {copy.questionLabel}
            </label>
            <textarea
              id="portfolio-question"
              className="mt-5 block min-h-14 w-full resize-none rounded-md border border-divider bg-canvas p-4 text-ink-muted placeholder:text-ink-muted"
              rows={2}
              placeholder={copy.questionLabel}
              disabled
              aria-describedby="portfolio-question-availability"
            />
            <p
              id="portfolio-question-availability"
              role="status"
              className="mt-3 text-sm text-ink-muted"
            >
              {capabilities === null ? copy.questionChecking : copy.questionUnavailable}
            </p>
            <ul className="mt-4 flex flex-wrap gap-2" role="list">
              {copy.questionExamples.map((example) => (
                <li key={example} className="portfolio-status">
                  {example}
                </li>
              ))}
            </ul>
          </>
        )}
      </Card>
    </section>
  );
}
