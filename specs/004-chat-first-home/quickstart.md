# Verification Quickstart: Chat-first Home

From frontend/ using the existing Node 24 toolchain and committed lockfile:

```sh
npm ci
npm run lint
npm run typecheck
npm run format:check
npm run test:coverage
npm run build
npx playwright install --with-deps chromium
npm run test:e2e
npm audit --audit-level=high
```

Use the existing CI workflow for production/dev server orchestration,
performance evidence and backend/Spec Kit/security checks. Do not edit the
workflow or coverage thresholds to get a passing result.

## Acceptance checks

1. Visit /es and /en at 320, 768 and 1440 CSS px, light and dark. Confirm
   heading and question area precede featured projects and no horizontal
   overflow. Confirm question area is disabled, explained, with no form,
   submit action or assistant request. Verify the empty state.
2. Component tests: render synthetic approved entries with and without a
   destination; assert accurate content, optional link and empty state.
3. Exercise keyboard skip link, theme and language switch, reduced motion,
   and noindex/unsupported locale/production showcase regression checks.
4. Existing axe scans must remain clean; inspect actual contrast, zoom to
   200%, touch and screenshots separately. Report unperformed manual checks.
5. Existing production performance suite captures three controlled samples
   and compares LCP and CLS to its established budgets; record actual
   measurements and profile, not estimates.
6. Record exact head, CI run IDs, coverage and outcomes in verification.md;
   report limitations. No merge or deployment by the implementing agent.
