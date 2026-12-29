import { messages, type Locale } from "../../localization/messages";
import type { ProjectDetail } from "../projects/project-contract";
import { ConversationPresentations } from "./conversation-presentation";
import {
  isSafeCitationUrl,
  type ConversationEvent,
  type ConversationResponse,
} from "./conversation-schema";

type ConversationAnswerProps = {
  locale: Locale;
  response: ConversationResponse;
  onOpen: (id: string, trigger: HTMLElement) => void;
  onShow: (project: ProjectDetail, trigger: HTMLElement) => void;
};

export function ConversationAnswer({ locale, response, onOpen, onShow }: ConversationAnswerProps) {
  const copy = messages[locale];
  return (
    <>
      <p className="conversation-text">{answerText(copy, response)}</p>
      {response.presentations && (
        <ConversationPresentations
          locale={locale}
          presentations={response.presentations}
          onOpen={onOpen}
          onShow={onShow}
        />
      )}
      {response.sources.length > 0 && (
        <ul aria-label={copy.conversationSourcesLabel} className="conversation-sources">
          {citations(response).map((citation) => (
            <li key={citation.id}>
              {isSafeCitationUrl(citation.url) ? (
                <a href={citation.url} rel="noopener noreferrer nofollow">
                  {citation.title}
                </a>
              ) : (
                citation.title
              )}
              {citation.passages > 1 && (
                <> {copy.conversationPassages.replace("{count}", String(citation.passages))}</>
              )}
            </li>
          ))}
        </ul>
      )}
      {response.sourceGroups && <AnswerChecks copy={copy} events={response.events} />}
    </>
  );
}

function answerText(copy: (typeof messages)[Locale], response: ConversationResponse) {
  if (response.outcome === "supported") return response.answer;
  return response.clarification === "subject"
    ? copy.conversationClarifySubject
    : copy.conversationOutcomes[response.outcome];
}

function citations(response: ConversationResponse) {
  return response.sourceGroups
    ? response.sourceGroups.map((group) => ({
        id: `${group.documentId}/${group.revisionId}`,
        title: group.title,
        url: group.url ?? null,
        passages: group.passageIds.length,
      }))
    : response.sources.map(({ id, title, url }) => ({ id, title, url, passages: 1 }));
}

function AnswerChecks({
  copy,
  events,
}: {
  copy: (typeof messages)[Locale];
  events: readonly ConversationEvent[];
}) {
  const labels: Partial<Record<string, string>> = copy.conversationChecks;
  const checks = events.flatMap(({ type, status }) => {
    const label = labels[`${type}.${status}`];
    return label ? [label] : [];
  });
  if (checks.length === 0) return null;
  return (
    <details className="conversation-checks">
      <summary>{copy.conversationChecksLabel}</summary>
      <ul>
        {checks.map((check) => (
          <li key={check}>{check}</li>
        ))}
      </ul>
    </details>
  );
}
