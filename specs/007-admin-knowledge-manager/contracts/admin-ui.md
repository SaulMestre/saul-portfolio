# Private Administration UI Contract

**Status**: Feature 007 contract. Localized login, import/revision review,
document lifecycle controls and paginated listing are implemented.

## Routes

- `/[locale]/admin/login`: localized sign-in guidance and a single
  "Continue with GitHub" action. No password, recovery or alternate provider
  form.
- `/[locale]/admin`: protected document list, import action, pagination and
  status summary.
- `/[locale]/admin/documents/[documentId]/revisions/[revisionId]`: protected
  revision review. Content is rendered as plain text, not Markdown/HTML.

The import route is `/[locale]/admin/documents/new`; it accepts an optional
`documentId` query parameter to add a draft revision to an existing document.
The admin home includes the protected document list and import action. Document
titles link to their latest revision; the active publication and latest
revision state are shown separately.

`locale` is `es` or `en`. The UI has no public navigation link. Private routes
must be server-guarded for presentation and backend-guarded for authorization;
frontend hiding is not security. Add `noindex` metadata and no-store behavior.

## States

Every page and asynchronous action defines applicable loading, empty, success,
recoverable-error, unavailable, unauthorized and rate-limited states. A
database error is never presented as an empty list. Raw provider, database and
HTTP error text is never shown.

Use localized messages for:
- sign-in required, access denied, session expired, identity provider
  unavailable and rate limiting;
- validation errors for title, locale, source reference, format, encoding and
  file-size limit;
- publication outcomes: approved/indexed/published, approval rejection,
  indexing rejection, publication rejection and conflict;
- reindex staged as draft and retraction confirmed;
- no documents, no revisions, empty page and recoverable service failure.
- list loading, first-page empty, empty cursor page, unavailable, recoverable
  failure, unauthorized and rate-limited states.

## Interaction

- Sign-in begins a top-level navigation to the backend OAuth start endpoint.
  Return paths are limited to the two supported locale routes; never accept an
  arbitrary redirect URL.
- Import preserves safe form metadata on validation or transient failures,
  disables duplicate submission while pending and reuses an idempotency key
  for retries of the same request.
- Publish and retract require an accessible confirmation dialog. Focus enters
  the dialog, remains contained, and returns to the triggering control on
  cancel/close. Submit is disabled while pending.
- Reindex clearly says that the active public revision remains unchanged until
  the new draft is explicitly published.
- After logout or 401, clear client-held admin state and navigate to localized
  sign-in; do not cache document content across users/sessions.
- Pagination is bounded to 20 items by default and represented by an opaque
  keyset cursor in the URL. Previous/next links are keyboard reachable and
  omitted at their respective page boundaries.

## Accessibility and responsive behavior

- Semantic headings, labels, buttons, form errors and accessible names.
- Visible keyboard focus, logical tab order, escape/cancel behavior in dialogs,
  and focus restoration.
- Announce async outcomes and validation messages using appropriate live
  regions, without repeatedly announcing document content.
- Status is conveyed with text and not color alone.
- Confirm with automated axe checks in both locales plus manual keyboard and
  narrow-mobile review. No unintended horizontal overflow from 320 px to
  desktop.

## Localization

All UI copy is in the existing English/Spanish localization resource
(`frontend/src/localization/messages.ts` or a feature-local resource using the
same locale type). Document titles/content remain owner-provided data and are
not translated automatically.
