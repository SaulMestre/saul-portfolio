# Data model changes

| Entity | Fields / invariant |
|---|---|
| `knowledge.documents` | `has_ever_been_published boolean not null default false`; active revision implies true; successful publication sets true and withdrawal never clears it. |
| `administration.mfa_challenges` | Hashed random key (unique), numeric owner ID, credential version, issued/expires UTC, consumed UTC nullable. Five-minute maximum lifetime. No raw key, code or secret. |
| `administration.mfa_owner_state` | Unique configured owner, current credential version, last accepted TOTP step, bounded consecutive-failure timestamps/window and lockout expiry. Atomic row locking/transaction protects replay and rate limit; rotation monotonic. |
| Existing administrator sessions | Existing protected ticket includes verified MFA and credential version; no TOTP secret in ticket. Reject older/missing markers and versions. |
| Existing audit events | Existing minimized fields, stable MFA/maintenance outcome codes; no new content, raw code, IP or provider response. Cleanup only old records. |

Publication summary: active pointer → `Published`; otherwise true history → `Retracted`; otherwise `NotPublished`. Backfill from active pointers and confirmed successful publish/retract audit evidence only. No inference from approved/indexed drafts. Add explicit schema constraints and expiry indexes; validate generated migration and snapshot. Cleanup expired challenges in bounded work, keeping replay/rate-limit state until rotation/required retention. Keep data-protection key material and TOTP secret in managed secret storage, never audit or document tables.
