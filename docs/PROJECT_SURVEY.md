# Project Survey and Prioritized Roadmap

- Survey date: 2026-07-27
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
| Backend tests | 113/113 pass |
| Frontend lint and type-check | Pass |
| Frontend production build | Pass |
| Playwright E2E | 16/16 pass with SQL Server, MongoDB, Redis, API, and web |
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

Gaps: conversation deletion is still a UI placeholder, the client has no unit
or component test suite, and most message/realtime rules are not directly
covered by backend tests. The offline queue and optimistic state paths deserve
targeted failure/reconnect tests before deeper state-management migration.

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
hardening, email notifications for offline users, and device-token endpoints.

Gaps: uploads live on the API filesystem, which is unsuitable for horizontal
scaling or ephemeral containers. Media ownership is inferred from filenames
rather than a durable ownership record, content inspection is limited, and
there is no malware scan. Device tokens do not feed a real Web Push/FCM/APNs
provider, so the product surface currently promises more than the delivery
implementation provides.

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

1. **Deployment storage:** move user media to S3-compatible object storage
   (MinIO locally; managed S3-compatible storage in deployment), store ownership
   metadata, and use signed or policy-controlled deletion.
2. **Media security:** validate magic bytes for every supported format, add
   malware scanning/quarantine for documents, and replace filename-derived
   ownership with durable media records.
3. **Product completeness:** implement archive/delete conversation behavior,
   either complete the sticker-store action or remove its placeholder, and
   replace synthetic browser device tokens with a real Web Push subscription.
4. **Regression depth:** add backend tests for message/group/channel
   authorization and scheduling, plus Vitest/React Testing Library coverage for
   auth, optimistic updates, and offline retry.
5. **Incremental decomposition:** extract `ChatPage` management flows and split
   the three largest backend classes behind tests. Avoid a wholesale rewrite.
6. **Operations:** add staging deployment manifests, trusted reverse-proxy
   forwarding, backup/restore procedures, centralized logs/traces, error
   monitoring, and secret management.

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
