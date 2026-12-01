# Verification: Chat-first Home

## Approved baseline

PR #15 merged at 3a2341a9a66b50d08e7919a534a2b1f052e8579f.
Engineering run 46665664938 and secret scanning 46665664823 succeeded.
The cross-spawn lock correction is included in that baseline.
PR #16 merged at afc8d1ed85b942d04f8e1fd8da3a76a86bbbf4a6;
engineering run 46668141390 and secret scanning 46668141183 succeeded.
No dependency or workflow change is introduced by this implementation.
The fresh audit remains a required check.

## Candidate

Tests were authored before the corresponding implementation, but no local
red or green execution is claimed: the GitHub connector cannot execute
the repository's pinned toolchain in the owner checkout. A coherent
candidate is submitted as a draft for the existing CI workflow.
The home uses localized static presentation, a disabled native question
field with a visible explanation, and an empty approved project collection.
Synthetic records exercise the host-neutral card and optional link.
The new browser tests cover both locales, themes and three widths.
No request, storage, fake response, external assistant controls or
unapproved public content is introduced.

All candidate build, test, audit, coverage and browser results remain
pending until observed on the current head. Manual zoom/touch/visual
review and owner visual acceptance remain open (including outstanding
feature 003 items). No deployment or MCP compatibility claim.
