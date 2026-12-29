# Deterministic Evaluation Protocol

No baseline or target has been measured. Before application changes, capture current query-only hybrid retrieval using deterministic fake readers/embeddings/generation and unchanged limits, then rerun the same cases against the candidate. A lexical-only comparison is useful but not the primary baseline. Use synthetic approved-for-test projects Alpha and Beta with separate public documents and explicit technology names, same-title distinct documents and withdrawn/private negative fixtures isolated in tests.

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
