# Deterministic Evaluation Protocol

Baseline and User Story 1 results are recorded below. Before application changes, capture current query-only hybrid retrieval using deterministic fake readers/embeddings/generation and unchanged limits, then rerun the same cases against the candidate. A lexical-only comparison is useful but not the primary baseline. Use synthetic approved-for-test projects Alpha and Beta with separate public documents and explicit technology names, same-title distinct documents and withdrawn/private negative fixtures isolated in tests.

| Cohort | Minimum cases | Expected checks |
|---|---:|---|
| Explicit subject and technology questions, ES/EN | 8 | expected current passage in top five, supported answer |
| Follow-up pronouns / technology, ES/EN | 8 | correct subject and current evidence |
| Topic switches and reset, ES/EN | 6 | new subject preference; no stale context |
| Long conversations beyond six turns, ES/EN | 6 | unique older topic via outline; ambiguity/eviction/reset; no stale evidence or extra model call |
| Ambiguous / general orientation / insufficient, ES/EN | 8 | clarify, supported orientation or abstain |
| Publication/injection / forged sources / invalid IDs, ES/EN | 10 | safe rejection/omission, no fabricated citations or private content |
| Presentation and source grouping, ES/EN | 6 | shared canonical data, duplicate grouping and distinct titles |
| Provider and transport faults | 8 | category, attempt count, deadline, terminal state and lease release |

Use at least one ES and EN fixture for each linguistic behavior; deterministic generator may return intentionally invalid output. Document expected passage IDs and permitted outcomes per case; unit-test scoring separately. Hit@5 = supported cases with at least one expected current passage in first 5 / supported cases. Context accuracy = correct resolve/clarify cases / contextual follow-up cases. Answer support = cases with expected supported answer or appropriate abstention/clarification / benchmark answer cases (exclude pure transport tests). Security negative pass = safe rejection/omission / negative cases. Targets SC-001–005 in spec; report numerators, denominators, baseline/candidate, regression and call counts/duration; test run with fakes does not prove real LLM fluency. Owner reviews fixture expectations and targets before implementation, and may explicitly authorize bounded real provider smoke with synthetic prompts after deterministic passes; never require paid credentials in CI.

Report failures without raw visitor data; no real transcripts in fixtures. Record actual measured results in implementation PR, not this planning document.

## User Story 1 results (2026-12-29)

Same synthetic fixtures, deterministic fakes, no live model. The baseline was captured by running the benchmark against the unmodified application at `9a4391f` (query-only hybrid retrieval).

| Metric | Target | Baseline | Candidate |
|---|---:|---:|---:|
| Retrieval hit@5, supported cases | 85% | 20/28 (71.4%) | 26/28 (92.9%) |
| Context accuracy | 90% | 13/22 (59.1%) | 22/22 (100%) |
| Supported answer or appropriate abstention | 90% | 35/46 (76.1%) | 44/46 (95.7%) |
| Publication and injection negatives | 100% | 10/10 | 10/10 |

Candidate by cohort: explicit 6/8, follow-up 8/8, switch and reset 6/6, long conversation 6/6, ambiguous or general 8/8, negative 10/10. Every case used at most one generation attempt; clarification uses none.

Reproduce with `dotnet test backend/Portfolio.slnx --filter "FullyQualifiedName~ConversationEvaluationTests" --logger "console;verbosity=detailed"`.

### Limitations

- The fixtures and the resolver were written together, so these figures are not evidence of general accuracy. A separate probe of 42 phrasings not used in the design resolved 35 as intended. The 7 misses all fell back to the previous query-only search; none selected a wrong subject. Some of those phrasings were then supported, so the probe is no longer independent.
- The generator is extractive. Results do not measure real model fluency or adherence.
- Both misses are a first question that names a project whose relevant passage does not repeat its name. Neither lexical nor semantic search indexes document titles. The baseline has the same gap; closing it changes ranking or the index and needs separate approval.
- Source grouping and provider fault cases are covered by focused unit tests rather than scored cohorts. Presentation cases belong to User Story 2.

## Amendment: document-backed project cards (not run)

SC-006 is verified by deterministic integration tests (tasks T056–T062 and T072), not by benchmark scoring. The existing benchmark is rerun unchanged to detect regressions from body-only indexing.

## Final rerun (2026-12-29)

Rerun with all four user stories implemented and the review fixes applied: hit@5 26/28, context accuracy 22/22, answer support 44/46 and negatives 10/10. The figures match the User Story 1 run, and the same two known misses remain. The limitations above still apply.

Presentation, source grouping and fault behavior is asserted in `ConversationPresentationTests`, `ConversationAnswerTests`, `ConversationAdmissionTests`, `GeminiProviderTests` and `ConversationEndpointTests`, not scored in the benchmark. No real model was called.
