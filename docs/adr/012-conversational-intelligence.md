# ADR 012: Shared conversational capabilities, versioning and safe progress

**Status**: Accepted with the Feature 012 plan on 2026-12-29. **Specification**: [Feature 012](../../specs/012-conversational-intelligence/spec.md)

## Context

The assistant searched published knowledge using only the current message, so a follow-up such as "What technologies does it use?" could retrieve another project. The website and MCP needed the same knowledge and project views without sharing sessions or a model. Deployed web clients validate responses strictly, so any new field breaks them.

## Decisions

1. **The server resolves context deterministically.** `ConversationFocusResolver` derives the subject from validated citations of earlier turns and a bounded outline (eight topics, five facets each, 2 KiB). Explicit names win; ambiguous references are clarified without retrieval or generation. The outline is an index, never evidence: every fact is retrieved again.
2. **A subject is a published document.** Documents whose titles share their distinctive words count as one subject for focus. Citations are still grouped by document and revision, never by title.
3. **The model proposes views; the server builds them.** A proposal contains only a kind and project identifiers. `ConversationPresentationResolver` checks the association with cited evidence, or an explicit catalog question, and hydrates the data from `ProjectQueries`. An invalid proposal is dropped and the answer is kept.
4. **Version 2 is opt-in through `X-Portfolio-Conversation-Version: 2`.** Without the header the original shape, statuses and waits are unchanged. Version 2 extensions are optional and validated one by one.
5. **Progress is real and coarse.** The optional event stream reports stages that started and one validated terminal frame. It never carries tokens or partial answers. It is off by default (`Conversation:StreamingEnabled`) until incremental delivery is verified through the deployed ingress.
6. **MCP shares retrieval, not conversations.** `search_knowledge` and `fetch_knowledge` use the same published retrieval, with no session and no language model. The host owns its model and history.

## Alternatives rejected

- Rewriting questions or summarizing history with a model: adds a call, latency, quota use and a new injection path.
- Adding optional fields to version 1: breaks strict clients already deployed.
- Model-generated markup or links: bypasses publication and safety checks.
- Streaming tokens: shows text before its sources are validated.
- Automatic retries: consume quota and can duplicate requests.

## Consequences

- Reference detection uses bilingual word lists. Unrecognized phrasing falls back to the previous search of the message as written.
- Other channels can reuse `ContextualQuery` without depending on web sessions.
- Document titles are not indexed, so a first question that only names a project can miss passages that do not repeat the name. Fixing this changes the index or ranking and needs a separate decision.
- **Rollback**: older clients keep using version 1. Turn streaming off with its setting, or revert the feature commits. There is no schema to roll back.
