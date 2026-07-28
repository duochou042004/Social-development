# Project Survey and Prioritized Roadmap

- Survey date: 2026-07-28
- Initial branch baseline: `develop` at `89ecfb7`
- Repositories:
  [GitHub](https://github.com/duochou042004/Social-development) and
  [GitLab](https://gitlab.com/duochou042004/Social-development)

## Executive assessment

This is more than a basic chat demo. It is a broad messaging MVP with real
authentication, one-to-one and group messaging, channels, media, reactions,
offline retry, and realtime delivery. The strongest parts are the implemented
feature breadth, clean compilation, and the existing end-to-end regression
suite.

The main gap is not another headline feature. It is the distance between a
working MVP and an operable product: dependency hygiene, deployment/storage
design, incomplete UI actions, limited tests around the largest business
services, and several state-management and security details. Video calling
should follow those foundations rather than compete with them.

## Latest verified state

The checks were rerun on the stacked hardening branch after the initial
`develop` survey:

| Check | Result |
| --- | --- |
| Git state | Review branch based on the mirrored `develop` baseline |
| Backend Release build | Pass, 0 warnings, 0 errors |
| Backend tests | 175/175 pass |
| Frontend lint and type-check | Pass |
| Frontend production build | Pass |
| Playwright E2E | 20/20 pass with SQL Server, MongoDB, Redis, API, and web |
| GitHub branches copied to GitLab | `main` and `develop`, exact commit hashes |

## Product capability survey

### Authentication and accounts

Implemented: email OTP through Brevo, JWT access tokens, rotated HttpOnly refresh
cookie, profile/avatar editing, privacy settings, and logout/revocation.

Gaps: there is no password/passkey or social sign-in alternative, account
recovery is coupled to the email provider, and first-run onboarding is minimal.
The Development-only OTP support endpoint is correctly environment-gated but
must never be enabled by a deployed environment configuration.

### Messaging

Implemented: one-to-one chat, SignalR delivery, typing, editing/deletion,
replies, forwarding, reactions, search, read receipts, media, stickers/GIFs,
and an IndexedDB-backed outgoing queue.

The sticker picker now includes a real pack catalog rather than a placeholder:
default packs are available to everyone, optional packs can be added or
removed, persisted selection recovers when a pack disappears, and service
guards prevent default, missing, or duplicate membership mutations. The Hand
Gestures pack is now optional; the data migration preserves it for existing
users so the change does not silently remove their prior experience.

Conversation hiding is implemented as reversible, per-user archiving: it does
not delete shared history or remove group/channel membership, repeated requests
are safe, and new activity restores the chat. The client still has no unit or
component test suite, and most message/realtime rules are not directly covered
by backend tests. The offline queue and optimistic state paths deserve targeted
failure/reconnect tests before deeper state-management migration.

### Groups and channels

Implemented: roles, ownership transfer, invites, membership approval,
moderation, settings, pins, mentions, read receipts, discovery/subscription,
scheduled channel posts, views, and realtime updates.

Gaps: the largest permission and realtime implementations remain concentrated
in `GroupService`, `MessageService`, and `ChatHub`. The E2E suite covers a useful
happy-path slice, but it does not yet cover bans/mutes, invite expiry, channel
publishing/scheduling, or negative authorization cases end to end.

### Media and notifications

Implemented: image/video/audio/document upload, thumbnails, attachment
hardening, VAPID Web Push for offline browsers, and email fallback.

New uploads now support S3-compatible storage, durable SQL ownership records,
stable range-capable delivery URLs, signature/container inspection, and a
fail-closed ClamAV gate before durable persistence. Legacy attachments still
use their filesystem URLs and filename-derived ownership and have not been
retroactively scanned. Browser notification permission is explicit in Settings;
subscriptions are synchronized per account, expired endpoints are removed, and
notification clicks deep-link to the relevant conversation. Native mobile
FCM/APNs clients remain outside the current web application scope.

## Engineering findings

### Addressed in the GitLab/security baseline

1. Created the public GitLab counterpart and copied `main` and `develop` without
   changing GitHub's role as local `origin`.
2. Added GitLab CI parity for backend, frontend, and full-stack Playwright jobs.
3. Removed obsolete SignalR 1.1 and patched .NET/MongoDB dependencies. NuGet
   audit moved from multiple high/moderate advisories to zero.
4. Updated safe frontend dependencies, reducing npm's report from 16 advisories
   to 7 residual build-tool/RSC reports.
5. Prevented the scheduled-post worker from contacting real infrastructure in
   the `Testing` environment, reducing the backend suite from about 37 seconds
   to about 5 seconds on this machine.
6. Moved the access token from `localStorage` to memory, restored sessions via
   the HttpOnly refresh cookie, coalesced concurrent refresh attempts, and made
   SignalR reconnect with the current token.
7. Prevented unpublished scheduled posts from leaking through message history,
   search, unread/pending delivery, direct reads, and conversation previews.
8. Restricted reply references to published messages in the same conversation,
   and hid media URLs from deleted reply previews.
9. Hardened media deletion with exact filename ownership, allowed-directory,
   and path-containment checks instead of substring matching.
10. Parameterized the API public origin and credentialed CORS origins, removed
    conflicting wildcard media CORS headers, and added fail-fast Production
    validation for hosts, HTTPS origins, JWT, databases, and Brevo settings.
11. Wired local SQL Server and MongoDB Compose credentials to `.env` values
    instead of silently ignoring the documented variables.

### Highest-priority remaining work

1. **Legacy media:** plan migration, rescan, or expiry for remaining
   filename-owned attachments; consider content disarm for high-risk documents.
2. **Regression depth:** add backend tests for message/group/channel
   authorization and scheduling, plus Vitest/React Testing Library coverage for
   auth, optimistic updates, and offline retry.
3. **Incremental decomposition:** extract `ChatPage` management flows and split
   the three largest backend classes behind tests. Avoid a wholesale rewrite.
4. **Operations:** add staging deployment manifests, trusted reverse-proxy
   forwarding, backup/restore procedures, centralized logs/traces, error
  monitoring, and secret management.

### Durable-media increment

The next stacked branch addresses the original top storage risk:

- New uploads are stored behind a filesystem/S3-compatible abstraction.
- SQL `MediaAssets` rows record the owner, object keys, type, original name,
  byte lengths, and soft-deletion state.
- Stable API delivery routes support `GET`, `HEAD`, and single byte ranges, so
  audio/video seeking works without exposing provider credentials or URLs.
- Image decoding and format/container signatures reject extension-spoofed
  images, documents, Office packages, archives, audio, and video before storage.
- Deletion is authorized from the durable ownership record. The row is hidden
  before object cleanup so a temporary provider outage cannot re-expose an
  attachment the owner attempted to delete.
- Legacy `/media/...` URLs and their hardened filename deletion path remain
  intact, avoiding a message-history migration.
- Production startup rejects local filesystem media storage; local development
  can use either the filesystem or the pinned Compose MinIO service.

### Malware-scanning increment

- Every accepted avatar, image, video, audio, and document upload is streamed
  through ClamAV before the object or SQL ownership row is created.
- Detected content is rejected without persistence. Scanner outages, timeouts,
  protocol errors, and configured-size mismatches fail closed as retryable
  service failures.
- Production startup requires scanning to be enabled, and `/health/ready`
  checks the scanner alongside SQL, MongoDB, Redis, and media storage.
- The local Compose profile uses the official supported ClamAV 1.4 LTS image,
  persists signature databases, raises its stream limit to the application's
  100 MiB upload ceiling, alerts on engine limits, and binds TCP to loopback.
- Legacy files are deliberately not claimed as clean; they require a separate
  migration/rescan policy.
- New avatars now use the same durable stable-asset route; replacing an avatar
  cleans up its previous durable object while legacy `/avatars/...` values
  remain readable and are removed on the next successful replacement.

### Conversation-archiving increment

- The sidebar's nonfunctional delete gesture is replaced with per-user archive
  semantics and clear copy that shared history is not deleted.
- The SQL membership records carry archive state and timestamp; list queries
  omit archived memberships while authorization remains intact.
- Incoming unread activity restores archived conversations, and explicitly
  starting an existing one-to-one chat reuses and restores the same record.
- Touch swipe and desktop keyboard/hover actions share the same API path.
- Backend service and authenticated HTTP tests cover user isolation and
  idempotency; Playwright covers archive followed by realtime restoration.

### Sticker-pack catalog increment

- The picker exposes an accessible pack-management catalog with explicit
  included, add, and remove states instead of a nonfunctional action.
- Default packs remain universal and immutable by membership APIs; optional
  packs can be added once and removed safely.
- Hand Gestures becomes the first optional pack. The migration creates
  explicit membership for existing users before changing its default status,
  preserving their visible pack set and ordering across upgrade and rollback.
- Unit and authenticated HTTP tests cover ordering, duplicate/default/missing
  guards, and the add/remove lifecycle. Playwright verifies the complete
  browser flow.

### Web Push increment

- Replaced random localStorage device UUIDs with real Push API subscriptions
  (`endpoint`, `p256dh`, and `auth`) stored per account in SQL Server.
- VAPID delivery is restricted to an explicit push-service host allowlist.
  Production startup validates the subject, P-256 keys, TTL, and allowlist
  before migrations or network access.
- Offline delivery fans out to registered browsers, removes endpoints returning
  `404`/`410`, and falls back to the existing Brevo email path only when no
  browser push succeeds. Connected SignalR users do not receive duplicates.
- Settings now owns explicit permission/enable/disable behavior. The service
  worker displays closed-tab notifications and opens the exact conversation;
  logout removes the account association before revoking the session.
- Unit and authenticated HTTP tests cover validation, account isolation,
  duplicate registration, stale cleanup, fallback, and online suppression.
  Playwright covers Settings readiness plus conversation deep-linking.

## Video calling recommendation

Defer video calling until authentication/session handling, deployment,
observability, and media/storage boundaries are stable. A safe implementation
plan is:

1. Start with one-to-one calls and a small call-state model
   (ringing/accepted/declined/ended/missed).
2. Reuse SignalR only for call signaling and presence; carry media through
   WebRTC.
3. Deploy a TURN service such as coturn from the beginning. STUN-only calling
   will fail for a meaningful share of real networks.
4. Add permission/device-selection UX, reconnect/timeout handling, and call
   notifications before group calls.
5. For group calls, adopt an SFU platform such as LiveKit, Jitsi, or mediasoup
   instead of routing peer-to-peer meshes or building media infrastructure from
   scratch.

The first video-call milestone should be considered only after the highest
priority deployment, configuration, and regression items above are green in a
staging environment.

## Repository synchronization policy

Two writable repositories can diverge. Until an automated mirror policy is
chosen, use GitHub as the source repository and push reviewed branches to both
remotes:

```bash
git push origin <branch>
git push gitlab <branch>
```

If GitLab later becomes the primary CI/CD and release platform, document that
change explicitly and configure a one-directional mirror. Do not accept
independent merges on both platforms without a synchronization rule.
