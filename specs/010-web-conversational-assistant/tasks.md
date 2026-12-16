# Tasks: Web Conversational Assistant

**Input**: Design documents from `specs/010-web-conversational-assistant/`.

**Prerequisites**: Owner approval of this specification, plan and tasks; approved feature 006 shared published-knowledge search contract.

**Tests**: Required by the project constitution. Add focused tests before the corresponding behavior and verify they fail before implementation.

**Organization**: Tasks are grouped by user story. No database migration, hosted service, deployment, paid provider or persistent transcript is in scope.

## Phase 1: Setup

**Purpose**: Verify shared dependencies and preserve the disabled, no-schema baseline.

- [x] T001 Verify the approved feature 006 published-knowledge Application contract and document exact integration types in `backend/src/Portfolio.Application/Knowledge/IPublishedKnowledgeReader.cs`
- [x] T002 Confirm assistant availability remains false without complete approved provider and proxy-auth configuration in `backend/src/Portfolio.Api/Program.cs` and add tests for disabled-by-default registration and runtime option defaults in `backend/tests/Portfolio.Tests/ConversationConfigurationTests.cs`
- [x] T003 [P] Add conversation feature test folders and synthetic-only test fixtures in `backend/tests/Portfolio.Tests/Conversations/` and `frontend/src/features/conversation/`

## Phase 2: Foundational

**Purpose**: Shared contracts and safe bounds that block all user stories.

- [x] T004 [P] Add failing tests for request validation, stable outcomes and safe public event types in `backend/tests/Portfolio.Tests/Conversations/ConversationContractTests.cs`
- [x] T005 Define typed request, outcome, evidence and event contracts in `backend/src/Portfolio.Application/Conversations/ConversationContracts.cs`; follow [data-model.md](data-model.md) for `AssistantOutcome.Value` and `PublishedEvidenceItem.Id`, `PublishedEvidenceItem.Title`, `PublishedEvidenceItem.Locale`, `PublishedEvidenceItem.Text` and `PublishedEvidenceItem.ApprovedAt`
- [x] T006 [P] Add failing frontend schema tests for API request/response validation in `frontend/src/features/conversation/conversation-schema.test.ts`
- [x] T007 Define strict frontend conversation request/response schemas in `frontend/src/features/conversation/conversation-schema.ts`
- [x] T008 Add API client and Next.js proxy tests for disabled, validation, timeout, same-origin enforcement, fixed destination, server-only auth injection, missing-token/trusted-peer failure, browser authorization/forwarding-header stripping, route/method allowlist, body/header bounds and cancellation in `frontend/src/features/conversation/conversation-api.test.ts` and `frontend/src/app/api/conversations/conversation-proxy.test.ts`
- [x] T009 Implement the centralized API client and fixed Next.js same-origin status/message/reset proxy handlers with server-only bearer authentication, trusted peer metadata forwarding, safe mapping of backend authentication failures and cancellation support in `frontend/src/features/conversation/conversation-api.ts` and `frontend/src/app/api/conversations/`
- [x] T010 [P] Add failing tests for provider-neutral language-model contracts, failure normalization (`AiProviderGuard`), provider selection and option validation in `backend/tests/Portfolio.Tests/Ai/LanguageModelProviderTests.cs`
- [x] T011 [P] Add failing tests for embedding descriptors, compatibility/reindex-required, batching, vector validation and cancellation in `backend/tests/Portfolio.Tests/Ai/EmbeddingProviderTests.cs`
- [x] T012 Define `ILanguageModelProvider`, `IEmbeddingProvider`, their request/result/usage/failure contracts, factories, `AiProviderSelector`, `AiProviderGuard`, `EmbeddingCompatibility`, `EmbeddingGenerator` and independent `LanguageModelOptions`/`EmbeddingOptions` in `backend/src/Portfolio.Application/Ai/`; follow [data-model.md](data-model.md) for `LanguageModelOptions.Provider`, `EmbeddingModelDescriptor.ModelId`, `EmbeddingModelDescriptor.ModelVersion` and `EmbeddingModelDescriptor.Dimensions`
- [x] T013 Implement configuration binding and dependency-injection registration for independently selected language-model and embedding providers with no production adapters in `backend/src/Portfolio.Infrastructure/Ai/AiProviderRegistration.cs`
- [x] T014 [P] Add deterministic test-only language-model and embedding providers and factories in `backend/tests/Portfolio.Tests/Ai/DeterministicProviders.cs`
- [x] T015 [P] Add architecture tests for own-interface use, substitutability, generation/embedding independence, provider-failure translation, absence of provider SDK dependencies in Domain/Application, disabled-without-provider behavior and test providers being unresolvable in production composition in `backend/tests/Portfolio.Tests/Ai/ProviderArchitectureTests.cs`

**Checkpoint**: Shared contracts are bounded, typed and testable without a real provider or database.

## Phase 3: User Story 1 - Ask about approved portfolio knowledge (Priority: P1)

**Goal**: Return a bounded answer only when supported by active published evidence; otherwise abstain.

**Independent Test**: Use synthetic published/unpublished passages and a deterministic test provider; verify only supplied published evidence can support a response and no-evidence cases abstain.

### Tests for User Story 1

- [x] T016 [P] [US1] Add application tests for published-only grounding, hostile retrieved instructions, no-evidence abstention, malformed provider output and source-ID validation in `backend/tests/Portfolio.Tests/Conversations/ConversationAnswerTests.cs`
- [x] T017 [P] [US1] Add API tests proving disabled configuration invokes neither retrieval nor generation, missing or invalid proxy authentication is rejected, and enabled test composition returns typed outcomes in `backend/tests/Portfolio.Tests/Conversations/ConversationEndpointTests.cs`

### Implementation for User Story 1

- [x] T018 [US1] Define the `IEvidenceRetriever` port, its lexical implementation over the shared published-knowledge queries (semantic-ready) and the conversation generation prompt/validation contracts in `backend/src/Portfolio.Application/Conversations/IEvidenceRetriever.cs`; follow [data-model.md](data-model.md) for `ConversationTurn.Role`, `ConversationTurn.Text`, `ConversationTurn.Outcome` and `ConversationTurn.SourceIds`
- [x] T019 [US1] Implement bounded orchestration, published-evidence selection and answer validation in `backend/src/Portfolio.Application/Conversations/ConversationService.cs`; follow [data-model.md](data-model.md) for `PublishedEvidenceItem.Id`, `PublishedEvidenceItem.Title`, `PublishedEvidenceItem.Locale`, `PublishedEvidenceItem.Text` and `PublishedEvidenceItem.ApprovedAt`
- [x] T020 [US1] Add scripted evidence-retriever and controllable-clock test doubles in `backend/tests/Portfolio.Tests/Conversations/ConversationTestDoubles.cs`
- [x] T021 [US1] Add the typed status GET and message POST endpoints, required server-to-server bearer authentication, disabled/unavailable behavior, cancellation and safe Problem Details mapping in `backend/src/Portfolio.Api/Conversations/ConversationEndpoints.cs` and register fail-closed `ConversationProxy:SharedToken` authentication in `backend/src/Portfolio.Api/Conversations/ConversationRegistration.cs`
- [x] T022 [US1] Register the assistant as disabled by default and validate `ConversationRuntimeOptions.MaximumConcurrentConversations` and `ConversationRuntimeOptions.SessionIdleTimeout` in `backend/src/Portfolio.Api/Conversations/ConversationRegistration.cs`; follow [data-model.md](data-model.md) for both option fields

**Checkpoint**: A test-composed API can answer grounded synthetic questions and safely abstain; production configuration still makes no provider call by default.

## Phase 4: User Story 2 - Continue or control a conversation (Priority: P1)

**Goal**: Support contextual follow-ups, cancellation, safe retries, reset and explicit session expiry without persistent transcripts.

**Independent Test**: Verify bounded server-owned context, request idempotency, same-session concurrency rejection, cancellation, reset and expiry using a controllable clock and test doubles.

### Tests for User Story 2

- [x] T023 [P] [US2] Add tests for configurable idle expiry, capacity rejection without eviction, turn bounds and reset in `backend/tests/Portfolio.Tests/Conversations/ConversationSessionStoreTests.cs`
- [x] T024 [P] [US2] Add tests for one generation per conversation, the default five global slots, a configured override, busy admission and slot release after success, failure, timeout and cancellation in `backend/tests/Portfolio.Tests/Conversations/ConversationAdmissionTests.cs`
- [x] T025 [P] [US2] Add API/UI tests for busy retry guidance, session expiry, retry, reset and cancellation in `backend/tests/Portfolio.Tests/Conversations/ConversationEndpointTests.cs` and `frontend/src/features/conversation/conversation.test.tsx`

### Implementation for User Story 2

- [x] T026 [US2] Implement bounded ephemeral session storage in `backend/src/Portfolio.Infrastructure/Conversations/InMemoryConversationSessionStore.cs`; follow [data-model.md](data-model.md) for `ConversationSession.ConversationId`, `ConversationSession.CreatedAt`, `ConversationSession.LastActivityAt`, `ConversationSession.Turns`, `ConversationSession.LastRequestId`, `ConversationSession.LastOutcome`, `ConversationTurn.TurnNumber`, `ConversationTurn.Role`, `ConversationTurn.Text`, `ConversationTurn.Outcome` and `ConversationTurn.SourceIds`
- [x] T027 [US2] Integrate the configurable idle timeout, per-session serialization, request idempotency, one-generation-per-conversation gate, global admission slots and cancellation into `backend/src/Portfolio.Application/Conversations/ConversationService.cs`; follow [data-model.md](data-model.md) for `ConversationRuntimeOptions.MaximumConcurrentConversations` and `ConversationRuntimeOptions.SessionIdleTimeout`
- [x] T028 [US2] Add the session reset endpoint and uniform expired-session handling in `backend/src/Portfolio.Api/Conversations/ConversationEndpoints.cs`
- [x] T029 [US2] Add the accessible conversation form, transient history, cancel/retry/reset controls, localized busy retry state and request-state rendering in `frontend/src/features/conversation/conversation.tsx`

**Checkpoint**: A visitor can control one bounded ephemeral conversation; restart, expiry and reset cannot restore old transcript state.

## Phase 5: User Story 3 - Understand assistant outcomes and sources (Priority: P1)

**Goal**: Display supported, insufficient, out-of-scope, restricted and operational outcomes with safe provenance.

**Independent Test**: Exercise every outcome and hostile/malformed evidence with deterministic inputs; verify event fidelity, safe citations and localized fallback behavior.

### Tests for User Story 3

- [x] T030 [P] [US3] Add tests for outcome/event fidelity and supported-source integrity in `backend/tests/Portfolio.Tests/Conversations/ConversationOutcomeTests.cs`
- [x] T031 [P] [US3] Add tests that hostile text, markup and unsafe URLs render as inert text and untrusted links in `frontend/src/features/conversation/conversation.test.tsx`

### Implementation for User Story 3

- [x] T032 [US3] Implement explicit scope, restriction, insufficient-knowledge and operational outcomes without exposing policy rationale in `backend/src/Portfolio.Application/Conversations/ConversationPolicy.cs`
- [x] T033 [US3] Validate provider sources against current published evidence and emit only safe structured events in `backend/src/Portfolio.Application/Conversations/ConversationService.cs`
- [x] T034 [US3] Render typed outcomes, source titles and safe citations without raw error/provider content in `frontend/src/features/conversation/conversation.tsx`

**Checkpoint**: Every visible outcome reflects an observed server decision; unsupported requests do not receive fabricated answers.

## Phase 6: User Story 4 - Use the chat accessibly and in either locale (Priority: P2)

**Goal**: Integrate the usable conversation experience into the approved home design with localization and accessibility.

**Independent Test**: Verify Spanish/English, light/dark, narrow/desktop layouts, keyboard-only usage, reduced motion and announced status changes.

### Tests for User Story 4

- [x] T035 [P] [US4] Add localized home tests for availability, suggested questions and accessible status updates in `frontend/src/features/shell/question-entry.test.tsx`
- [x] T036 [P] [US4] Add Playwright coverage for keyboard-only journeys, reduced motion, Spanish/English, light/dark themes and narrow/desktop viewports in `frontend/e2e/conversation.spec.ts`

### Implementation for User Story 4

- [x] T037 [US4] Add approved Spanish and English labels, suggested-question prompts, busy/retry copy, outcome copy and accessible descriptions in `frontend/src/localization/messages.ts`
- [x] T038 [US4] Replace the static disabled question entry with availability-aware composition while preserving the approved feature 009 visual system in `frontend/src/features/shell/question-entry.tsx`
- [x] T039 [US4] Add localized responsive conversation styles and accessible focus/status behavior in `frontend/src/features/conversation/conversation.css`

**Checkpoint**: Chat is keyboard accessible and localized when explicitly enabled; unavailable mode remains truthful and submits no questions.

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Security, operations, documentation and regression validation across stories.

- [x] T040 [P] Add chat abuse cases, trust boundaries, mitigations and residual risks in `docs/security/chat-threat-model.md`
- [x] T041 [P] Add failing tests for 5-per-conversation, 10-per-peer/IP and 60-global-per-minute request-frequency limits, including rejection of spoofed peer metadata, in `backend/tests/Portfolio.Tests/Conversations/PublicConversationSecurityTests.cs`
- [x] T042 Implement chat-specific conversation, peer/IP and global request-frequency limits using only peer metadata from an authenticated proxy, and safe `Retry-After` responses in `backend/src/Portfolio.Api/Security/PublicConversationSecurity.cs`
- [x] T043 [P] Add redacted structured outcome/latency metrics and tests proving request, session, peer/IP, credential, conversation-content and provider-payload values are not logged in `backend/src/Portfolio.Api/Conversations/ConversationObservability.cs` and `backend/tests/Portfolio.Tests/Conversations/ConversationObservabilityTests.cs`
- [x] T044 Update current/target behavior and disabled-by-default status in `docs/architecture.md`, `README.md` and `docs/development.md`
- [ ] T045 Run exact locked formatter, lint, typecheck, unit/coverage, relevant browser tests and backend build/tests; record exact commands/results in `specs/010-web-conversational-assistant/verification.md`

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependency on implementation; verify feature 006 contract and disabled baseline.
- **Foundational (Phase 2)**: Depends on Setup; typed contracts, provider-neutral AI ports (T010–T015) and frontend API schema block all stories.
- **User Story 1 (Phase 3)**: Depends on Foundation and the approved/implemented feature 006 retrieval contract.
- **User Story 2 (Phase 4)**: Depends on User Story 1's request/response and service contracts.
- **User Story 3 (Phase 5)**: Depends on User Story 1's typed outcomes and evidence selection.
- **User Story 4 (Phase 6)**: Depends on API and outcome contracts from User Stories 1–3.
- **Polish (Phase 7)**: Depends on all accepted stories.

### User Story Dependencies

- **US1 (P1)**: MVP; needs only shared retrieval and foundational contracts.
- **US2 (P1)**: Depends on US1's conversation service and endpoint.
- **US3 (P1)**: Depends on US1's answer/evidence contracts; can be implemented after US1 before US2 if the shared session contract is present.
- **US4 (P2)**: Depends on the API and outcome shape; final integration follows US1–US3.

### Parallel Opportunities

- T004, T006, T010 and T011 can be authored in parallel after the feature folders exist; T014 and T015 follow T012.
- T016 and T017 can be authored in parallel; they target application and API test files.
- T023, T024 and T025 can be authored in parallel before session-store changes.
- T030 and T031 can be authored in parallel; they target backend and frontend tests.
- T035 and T036 can be authored in parallel before localization/UI integration.
- T040, T042 and T043 can be authored in parallel after the corresponding behavior is stable.
- Do not parallelize tasks that edit the same conversation service, endpoint, component or test file.

## Parallel Example: User Story 1

```text
Task: Add grounding and abstention tests in backend/tests/Portfolio.Tests/Conversations/ConversationAnswerTests.cs
Task: Add disabled API and typed outcome tests in backend/tests/Portfolio.Tests/Conversations/ConversationEndpointTests.cs
```

## Implementation Strategy

### MVP First (User Story 1)

1. Verify the approved feature 006 search port and keep the production assistant disabled.
2. Add typed application/provider contracts and deterministic tests.
3. Implement grounded orchestration and safe outcomes.
4. Validate the API with synthetic published evidence and a deterministic test provider.
5. Do not configure or expose a real provider; proceed to session and UI stories only after the MVP passes.

### Incremental Delivery

1. Foundation + US1: deterministic grounded service and API contract.
2. US2: ephemeral session controls, cancellation, retry and expiry.
3. US3: typed outcome fidelity and safe evidence presentation.
4. US4: accessible localized integration with the approved home design.
5. Polish and run required quality gates; any real-provider activation, spend, retention or deployment remains a separate owner-approved gate.

## Traceability

| Requirements | Tasks |
|---|---|
| FR-001, FR-014 | T002, T017–T022 |
| FR-007, FR-017, SC-011 | T010–T015, T018 |
| FR-002, FR-013 | T004–T009, T021, T041–T042 |
| FR-003, FR-005, FR-006 | T016, T018–T022, T030, T032–T033 |
| FR-004, FR-008, FR-010, FR-016 | T023–T029, T041–T042 |
| FR-009 | T030–T034 |
| FR-011–FR-012 | T006–T009, T025, T029, T031, T034–T039 |
| FR-015 | T008–T009, T017, T021 |
| SC-001–SC-009 | T002, T016–T045 |
| SC-010 | T008–T009, T017, T021 |
