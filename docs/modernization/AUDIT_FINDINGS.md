# Audit Findings (Revalidated)

> Assessed: 2026-11-30 against `develop@8c6fe40` (no product-code changes since the
> 2026-08-15 review at `eb84105`; only documentation moved).
> Method: source reading, baseline commands (see [BASELINE_2026-11-30.md](BASELINE_2026-11-30.md)),
> package audits, and official advisory/lifecycle pages (see [UPGRADE_MATRIX.md](UPGRADE_MATRIX.md)).
> Relationship to the earlier register: `docs/RISK_AND_ISSUES.md` (R-01..R-22) remains the
> detailed rationale for its items. This file re-ranks them, records whether each was
> re-confirmed in code, and adds findings that the earlier review did not capture (marked **New**).

## Conventions

- **Severity**: Critical / High / Medium / Low, using the model in `docs/RISK_AND_ISSUES.md`.
- **Confidence**: High = verified in code or by a tool run today; Medium = verified code path,
  impact depends on deployment or runtime behavior not exercised here; Low = inference.
- **Fact** vs **Hypothesis**: every finding separates what the code/tool shows from what is
  inferred about impact.
- Line numbers refer to `develop@8c6fe40`.

## Ranked summary

| ID | Sev | Conf | Area | Finding | Prior ID |
| --- | --- | --- | --- | --- | --- |
| F-01 | High | High | Dependency / upload | Vulnerable ImageSharp 3.1.12 reachable from any authenticated image upload; decoder auto-detects TIFF regardless of extension (fixed T1.2 + T1.7) | **New** |
| F-02 | High | High | Platform | .NET 8 is out of support (2026-11-10); pinned 8.0.29 packages/runtime carry CVE-2026-114147; tests run on .NET 10 while the container runs .NET 8 | **New** |
| F-03 | High | Medium | Auth | OTP has no per-identifier failed-attempt budget; `verify-otp` is an extra oracle; IP limits trust a spoofable header and are per instance | R-06 (extended); fixed (T3.6) |
| F-04 | High | High | Trust boundary | Clients can set system/group/mention/media fields; `IsSystemMessage=true` also suppresses push | R-01 |
| F-05 | High | High | Authorization / realtime | Removed or banned members keep live SignalR group membership and keep receiving group/channel broadcasts until reconnect | **New** |
| F-06 | High | High | Privacy | Read-receipt privacy bypassed by hub broadcasts; group unread uses one global `Status` | R-02; fixed (T3.4) |
| F-07 | High | High | Delivery | Disconnect path can lose messages; no idempotency on `TempId`; hub swallows failures | R-03 |
| F-08 | High | High | Realtime | One connection per user, process-local registry | R-04 |
| F-09 | High | High | Privacy | Any user can enumerate emails via 2-character substring search; other users' email/phone returned | R-05 (sharpened); fixed (T3.8) |
| F-10 | High | High | Session | Refresh tokens stored raw; no reuse detection; concurrent refresh of one token succeeds twice | R-07 (extended); fixed (T3.7) |
| F-11 | High | Medium | Deployment | No forwarded-headers handling; cookie flags derived from `Request.IsHttps` | R-08 |
| F-12 | Medium | High | Dependency | npm: 10 High / 10 Moderate (4 High in production tree: axios, follow-redirects, react-router) | R-16 (updated) |
| F-13 | Medium | High | Abuse | SignalR hub methods have no rate limit and bypass DataAnnotations validation | **New** |
| F-14 | Medium | High | Consistency | Three divergent forward implementations; REST forward has no realtime fan-out or unread update | **New** |
| F-15 | Medium | High | Data integrity | Reactions are read-modify-write of the whole array; concurrent reactions are lost | **New** |
| F-16 | Medium | High | Performance | Channel post cost is O(subscribers) sequential SQL writes inside the hub call | **New** (extends R-13) |
| F-17 | Medium | Medium | Notifications | Channel subscribers are not push recipients (only `UserGroups` are queried), contrary to the Phase 3 requirement | **New** |
| F-18 | Medium | High | Toolchain | Node 20 (EOL 2026-04-30) in GitHub CI and web image; nginx 1.27 no longer listed; no SDK/Node pinning | R-22 (updated) |
| F-19 | Medium | High | Maintainability | Deprecated/unmaintained packages: FluentValidation.AspNetCore (deprecated), AspNetCoreRateLimit (last release 2022), xunit v2 (legacy) | **New**; fixed (T2.3, T3.6) except xunit v3, deferred (T2.4) |
| F-20 | Medium | High | Operations | Migrations/index creation at startup; no backup/restore/rollback runbook | R-10 |
| F-21 | Medium | High | Testing | No direct tests for MessageService, ChatHub, GroupService, ChannelService; EF InMemory; no frontend unit tests | R-17 |
| F-22 | Medium | High | Local security | Compose publishes SQL/Mongo/Redis/MinIO on all interfaces with known defaults (fixed T1.5) | R-09 (re-rated, see note) |
| F-23 | Medium | High | Lifecycle | Media/token/invite cleanup, anonymous media URLs, N+1 queries, no outbox, no telemetry, container hardening | R-11..R-15, R-18..R-21 (unchanged) |
| F-24 | Low | Medium | Accessibility | Only 5 of 42 component/page files use any ARIA/role attribute; no automated a11y check | **New** |
| F-25 | Low | High | Hygiene | `dotnet format` 36 diagnostics; 87 `console.*` calls in SPA; emoji in logs contrary to repository rules | R-22 (updated) |
| F-26 | Low | High | Contracts | `verify-otp` dead/misleading; `RefreshTokenRequest` unused; `Microsoft.AspNetCore.OpenApi` referenced but unused | R (review §9) |
| F-27 | Low | High | Realtime | Online group members receive each group message twice (group broadcast + per-user send); client dedupes by ID but double-marks read and skips the receipts setting on one path | **New** |
| F-28 | Low | Medium | Data retention | Delete-for-everyone clears content and `MediaUrl` but keeps `ThumbnailUrl`/`Metadata` (file name, size) in Mongo | **New** |
| F-29 | High | High | Secrets | A real-format Brevo (Sendinblue) API key is still publicly reachable on GitHub through `refs/pull/2/head` (commit `02b79b1`), although it is absent from `develop`/`main` history | **New** (session 2; sharpens K-07) |
| F-30 | Medium | High | Governance | Public GitHub repository: no branch protection on `main`/`develop`, Dependabot alerts and secret scanning disabled, no code scanning; GitLab mirror `develop` unprotected and 1 commit behind | **New** (session 2) |
| F-31 | High | Medium | Container | Web image base `nginx:1.27-alpine` is Alpine 3.21.3, end of support per trivy: 3 Critical / 74 High OS advisories (OpenSSL, curl, libxml2, musl, pcre2, zlib and others); API image (Debian 12, aspnet 8.0.34) has 1 Critical / 38 High, 6 with fixes available | **New** (session 2; extends F-18, R-20) |
| F-32 | Low | High | Portability | Unqualified image names (`nginx:1.27-alpine` in `web/Dockerfile`; `mongo:7.0`, `redis:7.2-alpine`, `clamav/clamav:1.4` in `docker-compose.yml`) do not resolve under Podman without unqualified-search registries | **New** (session 2) |
| F-33 | Low | High | CI supply chain | GitHub Actions referenced by mutable tags (8 uses in `ci.yml`), not commit SHAs | **New** (session 2) |
| F-34 | High | High | Authorization | Group members waiting for approval pass the message-access and `JoinGroup` checks (`IsApproved` is not tested) | **New** (session 15); fixed (session 16) |
| F-35 | High | High | Authorization | A banned channel member who is also subscribed keeps reading the channel and can subscribe again | **New** (session 16 QA); fixed (session 20) |

No finding is rated Critical. F-01 and F-03 are the two items most likely to be rated
Critical once the deployment shape is known (public exposure, proxy behavior).

## High

### F-01 ImageSharp advisories reachable through image upload (New)

**Fact**
- `src/MessagingApp.Api/MessagingApp.Api.csproj` pins `SixLabors.ImageSharp` 3.1.12.
- `dotnet list package --vulnerable` (2026-11-30) reports four High and two Moderate advisories:
  GHSA-v76p-62qx-wwq2 (tiled fax TIFF heap out-of-bounds write), GHSA-j3p4-wp97-rph4,
  GHSA-j9gm-c75j-xc9q, GHSA-jjfr-hcj7-qf5w, GHSA-gwg2-r3hj-4w44, GHSA-wmxv-xphr-5c9g.
  All are fixed in 3.2.0 (latest 3.x is 3.2.1) and 4.1.2+.
- `Services/MediaService.cs` `UploadImageAsync` (lines 96-215) checks only the file
  extension against `ImageExtensions` (`.jpg .jpeg .png .gif .webp .bmp`, line 21), then calls
  `Image.IdentifyAsync` and `Image.LoadAsync` with the default `Configuration` (all built-in
  decoders, including TIFF); the `DecoderOptions` only limit frames, metadata and target size. Unlike the video,
  audio and document paths (lines 241, 321, 399), it does not call
  `MediaContentInspector.MatchesExtensionAsync`.
- ImageSharp's default configuration detects the format from content, and includes the TIFF
  decoder. A TIFF payload named `x.png` therefore reaches the TIFF decoder.
- The avatar upload reaches the same path (`UserService.cs` line 136). A ClamAV scan
  (Production) and dimension checks run first but do not limit the decoder set.

**Hypothesis**
- Any authenticated user can crash the API process (all advisories include process
  termination) and the advisory for GHSA-v76p states that a crafted file may enable code
  execution. ClamAV scanning (Production) is not designed to catch decoder exploits.

**Fix**
1. Upgrade to `SixLabors.ImageSharp` 3.2.1 (same major; no API migration expected).
2. Decode with a `Configuration` that registers only JPEG/PNG/GIF/WebP/BMP, and reject when the
   detected format does not match the extension.
3. Add a regression test that uploads a TIFF renamed to `.png` and expects rejection.
4. Confirm the Six Labors license terms that apply to the project's use (license file linked
   from NuGet; not verified here).

**Status (2026-12-01)**: steps 2 and 3 done in T1.2 (decoder set limited to the five allowed
formats, extension match enforced, TIFF-as-PNG and mismatch regression tests). Step 1 is blocked:
3.2.x requires a Six Labors license key for Release builds (D-20); the remaining advisories are
under exception E-01 until T1.7. Step 4 (license terms) is open and moves with T1.7.

**Status (2026-12-02)**: step 1 done in T1.7: ImageSharp 3.2.1 (latest 3.x), `dotnet list --vulnerable`
reports no advisory for the API and test projects; E-01 closed. The Release build reads the key
from the `SIXLABORS_LICENSE_KEY` environment variable (GitHub Actions secret and GitLab CI
variable, stored by the owner); the T1.2 decoder restriction stays. Step 4 (license terms) is the
owner's, who obtained the key.

### F-02 .NET 8 end of support and runtime mismatch (New)

**Fact**
- API targets `net8.0` with `<RollForward>Major</RollForward>`; all Microsoft packages in the API project
  are 8.0.29. The Microsoft support policy page lists .NET 8 as out of support since
  2026-11-10, with 8.0.34 as the final patch.
- `GHSA-wr8v-9x5q-ggcm` / CVE-2026-114147 (High, DoS in SignalR Redis scale-out group
  removal) affects the ASP.NET Core runtime and `Microsoft.AspNetCore.SignalR.StackExchangeRedis`
  `<= 8.0.33`; fixed in 8.0.34 / 10.0.15 / 11.0.0. The project uses the Redis backplane.
- Transitive `MessagePack` 2.5.302 has GHSA-qhrr-8q5h-9q3h (Moderate); fixed in 2.5.303.
- `src/MessagingApp.Api/Dockerfile` builds with `sdk:8.0` and runs on `aspnet:8.0`.
- `tests/MessagingApp.Tests` targets `net10.0` (comment in the csproj explains the API rolls
  forward to .NET 10 at test time). The test run today executed on runtime 10.0.15.
- GitHub E2E installs only the .NET 8 SDK; GitLab backend uses the `sdk:10.0` image and
  GitLab E2E installs the 8.0 channel.

**Hypothesis**
- Tests and Production run different runtimes (10 vs 8), so a passing suite does not prove
  Production behavior. After 2026-11-10 no further .NET 8 security fixes will ship.

**Fix**
- Short term: none is sufficient on its own; 8.0.34 closes the current CVE but leaves the
  platform unsupported.
- Strategic: migrate API, tests, images and CI to .NET 10 LTS (see
  [ADR-0002](../adr/0002-target-dotnet-10-lts.md) and the upgrade plan).

### F-03 OTP brute-force resistance depends on spoofable, per-instance IP limits (extends R-06)

**Fact**
- `Services/OtpService.cs` `ValidateOtpAsync`: a wrong code returns `false` and leaves the
  stored code valid until its 5-minute expiry; there is no failed-attempt counter.
- `Controllers/AuthController.cs` `VerifyOtp` (line 64) returns success/failure for any email,
  independent of register/login; on success it consumes the OTP, so it is not used by the UI.
- `appsettings.json` `IpRateLimiting`: `RealIpHeader: X-Real-IP`, login 10/15 min,
  verify-otp 5/5 min, register 5/h, per client IP. `Program.cs` uses
  `AddInMemoryRateLimiting` and has no forwarded-header/trusted-proxy configuration.
- Codes are 6 digits (`RandomNumberGenerator.GetInt32(0, 1_000_000)`).

**Hypothesis**
- If the API is reachable without a proxy that overwrites `X-Real-IP`, each request can claim a
  new IP and bypass the per-IP rule, leaving 10^6 guesses in a 5-minute window with no other
  limit: an online account-takeover path. Multiple instances multiply any limit that remains.

**Fix**
- Per-normalized-email failed-attempt budget (for example 5) that invalidates the code; resend
  cooldown; shared (Redis) counters; trusted-proxy-only client IP; remove or gate `verify-otp`.

**Status (2026-12-23)**: fixed in T3.6 parts (a), (c) and (d). The hypothesis was confirmed first: with a new
`X-Real-IP` per request, a test client was never limited. Each code now accepts five attempts per
normalized email, counted atomically (in Redis when configured) before the comparison. A new code needs a 60-second wait, also after a failed delivery. Forwarded addresses count only
from `Deployment:TrustedProxies`. The IP limits count in Redis for all instances (part c, D-42).
`verify-otp` is removed (part d, D-40), and a sender that throws also leaves no usable code. Residual: an attacker with many addresses can
still try 5 codes per minute for one email, about 7,200 of 1,000,000 per day.
Anyone can also use up a known email's code with 5 wrong guesses; its owner must then wait up to 60
seconds for a new one, and repeating this can keep that person from logging in.

### F-04 Client-controlled trusted message fields (R-01, re-confirmed)

**Fact**
- `DTOs/MessageDtos.cs` `SendMessageRequest` exposes `GroupId`, `IsSystemMessage`,
  `SystemMessageType`, `Mentions`, `Type`, `MediaUrl`, `ThumbnailUrl`, `IsForwarded`.
- `Services/MessageService.cs` `CreateMessageAsync` copies them into the document
  (lines 58-77); `CreateScheduledMessageAsync` does the same (lines 118-141).
- `DispatchPushNotificationsAsync` returns early when `IsSystemMessage` is true (line 863).
- `Hubs/ChatHub.cs` `SendMessage` sends `MentionReceived` with a 140-character preview to every
  supplied mention ID that is online (lines 224-261), with no membership check.

**Hypothesis**: spoofed system messages, silent (push-suppressed) messages, cross-conversation
preview disclosure to arbitrary users, and unscanned external media URLs.

**Fix**: as R-01 / DEVELOPMENT_PLAN S1.

### F-05 Removed or banned members keep receiving group broadcasts (New)

**Fact**
- Connections join `conversation:{id}` SignalR groups only in `ChatHub.OnConnectedAsync`
  (line 60) and `JoinGroup` (line 285).
- The only removal is the caller-initiated `ChatHub.LeaveGroup` (line 297). A repository-wide
  search finds no `RemoveFromGroupAsync` in `GroupService`, `GroupsController`,
  `ChannelsController` or `InviteController`.
- `GroupService.RemoveMemberAsync` (line 247) and `BanMemberAsync` (line 413) change SQL rows
  (`UserGroups`, `UserConversations`) and write a system message, but never touch SignalR group
  membership.
- Broadcasts addressed to the SignalR group include `GroupMessageSent`/`ChannelPostPublished`
  with full message DTOs (`ChatHub.SendMessage` line 159), `MessageViewersUpdated`
  (lines 787, 849), and `GroupsController` group events (line 402).

**Hypothesis**: a removed or banned member whose tab stays open continues to receive every new
message in that group until the connection drops. The same applies to channel unsubscribe.

**Fix**: on remove/ban/leave/unsubscribe/delete, remove all of the user's connections from the
SignalR group (requires the multi-connection registry from F-08, or a per-user group plus
server-side membership filter). Add an integration test with two live connections.

**Status (2026-12-22)**: fixed in T3.3. The hypothesis was confirmed first: a live-connection test
showed the broadcast still arriving after remove, ban, leave, unsubscribe and delete.
`ConversationGroupEvictor` now removes every connection of the user on every node after the change
is committed, and `ChatHub` re-checks membership after joining a group. Residual risk: while Redis
is unavailable, connections on other nodes are not evicted and stay in the group until they
reconnect.

### F-06 Read-receipt privacy and group unread state (R-02, re-confirmed)

**Fact**: `MessageService.MarkMessageReadAsync` honors `ShowReadReceipts` (lines 351-370) but
`ChatHub.MarkConversationAsRead` (method at line 727; broadcasts at 787-811) and
`ChatHub.MessageRead` (method at line 822; broadcasts at 849-872) broadcast
`MessageViewersUpdated`, `ConversationMarkedAsRead` and `MessageStatusUpdated` unconditionally;
`MessageRead` ignores the result and does not check that `messageId` belongs to the
client-supplied `conversationId` (it only checks that the caller is a member of that conversation).
`GetUnreadMessagesAsync` filters on global `Status != "read"` and is unbounded (lines 456-474).

**Fix**: as R-02 / S2.

**Status (2026-12-22)**: fixed in T3.4 (session 17). `MarkMessageReadAsync`, the new
`MarkMessagesReadAsync` and `TrackViewAsync` return a `ReadReceiptResult` (conversation, changed, may
broadcast), and `ChatHub.MessageRead`, `MarkConversationAsRead` and the channel view endpoint send
viewer and read events only when it allows them: never for a reader with receipts off, a repeated
read, a sender's own message, or a message that is not in the given conversation (nothing is stored
then). Unread messages are those without the user in `ViewedBy`; groups and channels count from when
the user joined, and one call handles the newest 500. An accepted `MessageRead` and every
`MarkConversationAsRead` reset the reader's own unread count (the channel view endpoint does not).
Three related leaks were closed: `PostViewed` ignored the setting and the
channel/post match, message payloads listed readers with receipts off in `viewedBy` (in one-to-one
chats also through `viewCount`), and the web client cleared its own unread badge when somebody else
read the conversation.
Residual: `ViewedBy` does not store the setting at the time of reading, so turning receipts on
later shows earlier private reads, and turning them off hides earlier public ones; group and
channel `viewCount` still counts readers with receipts off, without naming them; the global
`Status` still turns "read" in a group with the first reader (display of the sender's ticks only).
Also residual (independent QA, 2026-12-22): a post recorded first by the channel view endpoint is
already viewed, so a later read neither sets its `Status` to "read" nor sends
`MessageViewersUpdated`; opening a conversation that holds a message still marked "sent" sends
`MessageStatusUpdated` with "delivered" also for a reader with receipts off, which can show when a
one-to-one chat was opened (existed before; usually the message was delivered on connect); and group
messages that somebody else read before this change count as unread once more, so the first open
after deployment can announce up to 500 old messages as just viewed.

### F-07 Message loss and duplication (R-03, re-confirmed)

**Fact**
- `web/src/hooks/useChatActions.ts` queues only when `navigator.onLine` is false
  (lines 65, 84); otherwise it logs that the message "will auto-send" and does nothing.
- `ChatHub.SendMessage` catches all exceptions and emits `MessageError` (lines 266-270), so
  `invoke` resolves; it also returns silently when the conversation is not found (line 148).
- `web/src/services/signalr.ts` does not use `withAutomaticReconnect`; `onreconnecting` never
  fires, so `reconnectAttempts` never increments and `onclose` retries every 5 s without bound.
- `Message.TempId` has no unique index; `CreateMessageAsync` does not deduplicate.
- **New detail**: `offlineQueueService.queueTextMessage(conversationId, content, replyToMessageId)`
  drops `mentions` for queued messages.

**Status (2026-12-22)**: server part fixed in T3.5 (first PR): `SendMessage` and
`SendMediaMessage` return a `SendAck` once the message is stored, a retry with the same `TempId`
returns the stored message without notifying recipients again, and a failure after the insert no
longer reports the send as failed. Index part fixed in T3.5 (third PR, D-35): a
unique partial index on (`senderId`, `tempId`) is created at startup, so two attempts at the same
moment store one message, and the lookup before each send uses it. If stored messages already share a
key, startup logs an error and goes on without the index until they are removed (query in
`docs/runbooks/RELEASE_AND_ROLLBACK.md`).
Client part fixed in T3.5 (second PR): every send goes through a stored queue and leaves it only on
its own acknowledgement; mentions are kept; retries are bounded and end in a visible failed state
with Retry and Discard; reconnecting is bounded, with a banner and a manual Reconnect. Client
residuals: an image whose upload fails is kept only by the open page and view, so it is lost on a
page reload or when another conversation is opened; if IndexedDB refuses a write, the message is kept
only until the page closes; a message discarded while it is being sent can still arrive; unsent
messages stay in IndexedDB after logout, for that user's next login; queue items from before T3.5
have no user ID, so they are shown as failed to whoever is signed in and sent only by a manual retry.
Residual: if the API stops or SQL Server fails between the insert and the fan-out, or MongoDB stores
the message but its reply is lost, a retry does not repeat the fan-out; recipients get the message
from the pending redelivery on their next connect, without an unread count or push (outbox,
ADR-0003 consequences).

**Fix**: as R-03 / S3 and [ADR-0003](../adr/0003-message-send-acknowledgement-and-idempotency.md).

### F-08 Single-connection, process-local presence (R-04, re-confirmed)

**Fact**: `Services/ConnectionRegistry.cs` is `ConcurrentDictionary<Guid, string>`;
`OnConnectedAsync` overwrites, `OnDisconnectedAsync` removes by user ID without comparing the
connection ID (ChatHub line 114). Direct sends, typing, read events and push suppression all use it.

**Fix**: as R-04 / S4 and [ADR-0004](../adr/0004-realtime-connection-routing-and-presence.md).

**Status (2026-12-19)**: single-node part fixed in T3.2: `ConnectionRegistry` keeps a set of
connections per user and a disconnect removes only its own connection ID; user-targeted events
go through `Clients.User` with `NameIdentifierUserIdProvider`.

**Status (2026-12-22)**: multi-node part fixed in T3.2b: with Redis configured,
`RedisConnectionRegistry` keeps connection IDs per user with a 90-second TTL renewed every 30
seconds, so all nodes give the same presence and push decision and connections of a crashed node
expire. Two-node tests run against Redis in the CI backend job.

### F-09 PII exposure and email enumeration (R-05, sharpened)

**Fact**: `UserService.SearchUsersAsync` (line 92) matches `PhoneNumber`, `DisplayName` or
`Email` by substring and returns `Email` and `PhoneNumber` for up to 20 users.
`UsersController.SearchUsers` (line 77) requires only 2 characters, so queries such as `@g` or
`.c` return other users' email addresses and phone numbers. Conversation participant DTOs include `PhoneNumber`.
The JWT also carries `Email` and `PhoneNumber` claims (`JwtService` lines 39-40).

**Fix**: as R-05 / S5; search by exact normalized email or display name only.

**Fixed in T3.8 (PR 121, D-45)**: responses about other users use `PublicUserDto` without email and phone; search
matches a display name or a whole normalized email; `GET /api/users/{id}` respects `showLastSeen`. The JWT keeps the
caller's own two claims. Residual: a search for a whole email shows whether an account exists.

### F-10 Refresh-token storage and rotation race (R-07, extended)

**Fact**: `AuthService.RefreshTokenAsync` looks up the raw token, sets `IsRevoked`, saves, then
issues a new token (lines 110-128). There is no concurrency token on `RefreshToken`, so two
concurrent requests with the same cookie can both pass the `!IsRevoked` check and both obtain
new sessions. Tokens are stored raw and never purged; the `Token` index is not unique.

**Fix**: hash at rest, conditional update (`ExecuteUpdate ... WHERE IsRevoked = 0`) and check
affected rows, token families with reuse detection, cleanup job.

### F-11 Reverse proxy, HTTPS and cookies (R-08, re-confirmed)

**Fact**: no `UseForwardedHeaders`, no HSTS; `AuthController.IssueRefreshCookie` uses
`Request.IsHttps` (line 190). Confidence is Medium because the impact depends on the
unspecified production topology.

**Status (2026-12-23)**: fixed in T3.6 part (a) (client address) and T3.9. `X-Forwarded-For` and `X-Forwarded-Proto`
count only from `Deployment:TrustedProxies`, so the cookie flags, HSTS and the HTTPS redirect follow the scheme the
client used. HSTS is sent outside Development (D-50). Residual: without configured proxies a TLS-terminated
deployment still gets Lax cookies without Secure; the API logs a warning at startup in Production.

## Medium

### F-12 npm advisories (R-16, updated)

**Fact** (`npm audit`, 2026-11-30): 20 advisories (10 High, 10 Moderate). Production tree:
`axios` 1.18.1 (12 advisories, fixed by 1.21.x), `follow-redirects` 1.16.0-1.16.1,
`react-router`/`react-router-dom` 7.18.1 (GHSA-qwww-vcr4-c8h2, fixed 7.18.2). Development tree:
`vite` 7.3.6, `source-map-js`, `nanoid`, `postcss-selector-parser` and others.

**Hypothesis**: browser exposure is low. Most axios advisories and all follow-redirects
advisories target the Node.js adapter; the react-router advisory applies only to RSC mode,
which this SPA does not use. Vite advisories affect the dev server only. Patch anyway and gate CI.

### F-13 Hub methods are unthrottled and unvalidated (New)

**Fact**: `Program.cs` applies `UseIpRateLimiting` to HTTP requests only; there is no
`IHubFilter` or per-user hub rate limit. SignalR does not run DataAnnotations, so
`[StringLength(5000)]` on `SendMessageRequest.Content` is not enforced on hub calls, and the hub
`AddReaction(string messageId, string emoji)` bypasses `AddReactionRequest` and its
`[StringLength(10)]`; the only server bound there is 10 reactions per user per message. The only bound is SignalR's default
32 KB maximum receive message size (no override found).

**Hypothesis**: one authenticated connection can send messages, reactions (any string as
"emoji"), typing events and mentions at unbounded rate.

**Fix**: hub filter with per-user token bucket and explicit validation of every hub command.

**Status (2026-12-22)**: fixed in T3.6 part (b). The hypothesis was confirmed first: 21 sends in a row and a
5001-character message reached the hub method. `Hubs/HubGuardFilter.cs` now counts every call per user
in fixed windows (`IAttemptCounter`, in Redis when configured) and applies the validation attributes on
the hub parameters and on `SendMessageRequest`. Values: `FEATURE_MAP_AND_CONTRACTS.md` section 3. Left: the
REST `AddReactionRequest` still allows only 10 characters, fewer than some emoji need. Message metadata has no
limit of its own beyond the 32 KB message size.

### F-14 Divergent forward implementations (New)

**Fact**
- `MessagesController.ForwardMessage` (REST, lines 176-237) creates messages but sends no
  SignalR events and does not increment unread counts.
- `ChatHub.ForwardMessage` routes through `SendMessage` (full fan-out).
- `ChatHub.ForwardMessages` uses `DeliverCreatedMessageAsync` (lines 662-690), which increments
  unread only for online recipients and never calls `MarkDeliveredAsync`, unlike `SendMessage`.
- None caps the number of target conversations.

**Fix**: one forward command in the service layer with one fan-out path.

**Status (2026-12-23)**: fixed in T3.10. `MessageDeliveryService` holds the fan-out of `SendMessage` and the one forward
command behind REST and both hub methods, with at most 50 targets on every path (D-54).

### F-15 Lost reaction updates (New)

**Fact**: `MessageService.AddReactionAsync`/`RemoveReactionAsync` read the document, mutate the
list in memory, and `Set` the whole `Reactions` array (lines 617-682).

**Hypothesis**: two users reacting at the same time overwrite each other's reaction.

**Fix**: atomic `$push`/`$pull` with filter conditions (or `$addToSet` on a composite key).

**Status (2026-12-23)**: fixed in T3.10; the hypothesis was confirmed first by a failing test. `$push` only when the
same reaction is not there yet, `$pull` to take it back. Residual: parallel calls of one user can pass the limit of 10.

### F-16 Channel post cost scales with subscribers (New)

**Fact**: `ChannelService.SubscribeAsync` adds a `UserConversations` row per subscriber.
`ConversationService.GetConversationByIdAsync` loads every `UserConversation` with `User` for
each hub call, and `ChatHub.SendMessage` performs one `IncrementUnreadCountAsync` SQL call per
participant sequentially (line 182). `MessageService.CanSendMessageAsync` loads all `UserGroups`
of the group for each message (lines 248-251).

**Fix**: set-based unread update, membership check by single-row query, and channel fan-out via
SignalR group without per-subscriber work in the request path.

### F-17 Channel subscribers not notified by push (New, needs product confirmation)

**Fact**: `MessageService.DispatchPushNotificationsAsync` selects recipients for both groups and
channels from `UserGroups` only (lines 891-918). Channel subscribers live in `UserChannels`
(with a `NotificationSetting`) and `UserConversations`.

**Requirement**: `docs/requirements/messaging-mvp-doc3.md` line 314 states that new channel posts
send push notifications, and REQ-NOTIF-001 (line 386) covers per-channel notification settings.

**Hypothesis**: subscribers who are not also `UserGroups` members never get Web Push/email for
channel posts, which contradicts the requirement. Confirm with a test before changing.

**Status (2026-12-23)**: fixed in T3.10 (D-53, D-54); confirmed first by a failing test. Residual: subscribers who are
not members have no way to change `UserChannels.NotificationSetting` (backlog CHANNEL-SUBSCRIBER-MUTE), and the push is
queued one subscriber at a time in the sender's request, or before the live event of a scheduled post (F-16).

### F-18 Toolchain support (R-22, updated)

**Fact**: GitHub CI `frontend` and `e2e` jobs use Node 20; `web/Dockerfile` uses `node:20-alpine`
(Node 20 EOL 2026-04-30). GitLab uses Node 24. `web/Dockerfile` final stage `nginx:1.27-alpine`;
nginx.org lists 1.30.x stable and 1.31.x mainline and no longer lists 1.27. No `global.json`,
`.nvmrc` or `engines`. Local environment here: .NET SDK 10.0.404, Node 26.13.1, npm 11.20.0.

### F-19 Deprecated or unmaintained packages (New)

**Fact** (NuGet, 2026-11-30): `FluentValidation.AspNetCore` 11.3.1 is marked legacy/deprecated;
`AspNetCoreRateLimit` 5.0.0 was last published 2022-12-03 and declares only `net6.0`;
`xunit` 2.9.2 is marked legacy in favor of `xunit.v3`. Transitive deprecated packages include
`System.Text.Json` 4.7.2 and `Azure.Identity` 1.11.4.

**Fix**: replace auto-validation with explicit validator invocation (or endpoint filter);
replace AspNetCoreRateLimit with `Microsoft.AspNetCore.RateLimiting` plus a Redis-backed store
for security-sensitive limits; plan xunit v3 after the .NET 10 migration.

**Status (2026-12-23)**: `FluentValidation.AspNetCore` was replaced in T2.3 and `AspNetCoreRateLimit` in
T3.6 part (c), by `IpRateLimitMiddleware` on the Redis counters (D-42). Left: xunit v3, its own task
(`docs/modernization/UPGRADE_MATRIX.md`).

### F-20 to F-23 Carried forward

Re-confirmed in code without material change: R-10 (startup migrations, `Program.cs` end),
R-17 (no `MessageServiceTests`, `ChatHubTests`, `GroupServiceTests`, `ChannelServiceTests`
files; integration factory uses EF InMemory), R-09 (Compose ports `1433`, `27017`, `6379`,
`9000`, `9001` unbound), R-11..R-15 and R-18..R-21.

Note on F-22: the earlier register rated R-09 High. This assessment rates it Medium because it
affects developer machines only and the credentials are documented local defaults; the fix is
still trivial and should be done early.

**Status (2026-12-02)**: fixed in T1.5. `docker-compose.yml` binds SQL Server `1433`, MongoDB
`27017`, Redis `6379` and MinIO `9000`/`9001` to `127.0.0.1` (ClamAV `3310` already was);
`podman-compose config` parses the file. The documented local default credentials remain and are
now reachable from the host only.

## Low

- **F-24** accessibility: `grep` finds ARIA/`role` usage in 5 of 42 component/page files. This is
  an indicator only; a real assessment needs axe/Lighthouse runs and keyboard testing (not run).
- **F-25** hygiene: `dotnet format --verify-no-changes` reports 36 whitespace diagnostics
  (35 on 2026-08-15); 87 `console.*` calls in `web/src`; emoji in log text (for example
  `ChatHub.NotifyLogout` line 129, `useChatActions.ts` line 68) contrary to
  `.github/copilot-instructions.md`.
- **F-26** dead contracts: `POST /api/auth/verify-otp`; `RefreshTokenRequest`;
  `Microsoft.AspNetCore.OpenApi` package referenced while Swashbuckle provides OpenAPI.
  **Status (2026-12-22)**: fixed. The package left in Phase 2 (D-29); the endpoint (D-40) and
  `RefreshTokenRequest` are removed in T3.6 part (d).
- **F-27** duplicate group delivery: `ChatHub.SendMessage` sends `GroupMessageSent` to the group
  and `ReceiveMessage` per online participant; `useSignalRChatEvents.ts` dedupes by `id`
  (lines 47, 484), but both handlers call `markMessageRead`, doubling `MessageRead` hub calls
  (database write plus group broadcast); the group handler (lines 482-488) also skips the client
  `readReceipts` setting, which adds to F-06.
- **F-28** delete-for-everyone retention: `DeleteMessageAsync` sets `Content` and `MediaUrl` to
  null but leaves `ThumbnailUrl` and `Metadata` in the stored document.

## Session 2 additions (2026-11-30, owner task H-1)

Tools run in session 2 (versions in [BASELINE_2026-11-30.md](BASELINE_2026-11-30.md), section
"Environment update"). Raw scanner output stayed in the session scratchpad and is not committed;
secret values are never reproduced. Re-run the commands in the baseline to regenerate evidence.

### F-29 Brevo API key reachable through a GitHub pull-request ref (New, High)

**Fact**
- `gitleaks git --log-opts=--all` on this checkout (83 commits, refs `develop`, `main`,
  `docs/modernization-assessment`) and on a mirror clone of the GitLab project: no findings.
- `gitleaks git --log-opts=--all` on a mirror clone of the GitHub repository (includes the 46
  `refs/pull/*/head` refs GitHub keeps): 1 finding, rule `sendinblue-api-token`,
  file `src/MessagingApp.Api/appsettings.json` line 29, commit `02b79b1`
  ("Add Brevo API Key", 2026-07-03), reachable only from `refs/pull/2/head`.
- PR 2 (`feature/p1-error-handling-and-deploy` into `develop`) shows as merged on 2026-07-03,
  but the commit is not an ancestor of the current `develop`, so branch history was rewritten
  afterwards. GitHub keeps pull-request refs, so the commit stays downloadable.
- `gh repo view`: the repository is **public**.
- The Brevo-format string in `StartupConfigurationValidatorTests.cs` (commit `8ec5278`) is
  22 characters and does not match the real key format; it is a fixture, not this key.

**Hypothesis**: anyone can fetch the key from the public PR ref, and it may have been harvested
already (automated scrapers watch public GitHub). Whether it was rotated is unknown (K-07).

**Fix (owner actions only)**: revoke/rotate the key in Brevo now if not already done; review
Brevo sending logs since 2026-07-03; then ask GitHub Support to remove the cached commit and PR
ref (history rewriting alone does not remove PR refs). Enable secret scanning and push
protection (F-30). Agents must not fetch or print the value.

### F-30 Repository governance controls are off (New, Medium)

**Fact** (`gh api`, read-only, 2026-11-30): `branches/main/protection` and
`branches/develop/protection` return 404 "Branch not protected"; Dependabot alerts endpoint
returns 403 "disabled"; secret-scanning alerts endpoint returns 404 "disabled"; code-scanning
returns "no analysis found". Open issues 0, open PRs 0. GitLab project (public,
`only_allow_merge_if_pipeline_succeeds=false`): `main` protected, `develop` not protected;
GitLab `develop` is at `eb84105` while GitHub `develop` is at `8c6fe40` (docs-only commit).

**Hypothesis**: anyone with write access (or a compromised token, including an agent's) can push
or force-push to `develop`/`main` without CI. This is also why the agent harness (H-2) adds a
local hook that blocks pushes to protected branches.

**Fix (owner, settings only)**: protect `main` and `develop` (PR required, CI checks required,
no force push); enable Dependabot alerts, secret scanning and push protection; decide whether
the GitLab project remains a mirror and, if so, how it is synced.

### F-31 Container base images carry many OS advisories (New, High)

**Fact** (images built locally with Podman 5.4.2 from the unchanged Dockerfiles; `trivy image`
0.76.2, 2026-11-30):

| Image | OS | Critical | High | Medium | Low | Notes |
| --- | --- | --- | --- | --- | --- | --- |
| API (`mcr.microsoft.com/dotnet/aspnet:8.0`, runtime 8.0.34) | Debian 12.15 | 1 | 38 | 115 | 97 | Critical is zlib CVE-2023-45853 (minizip, Debian "will not fix"); 6 Critical/High have a fixed package; app layer repeats the NuGet findings of F-01/F-02 (5 High, 3 Medium) |
| Web (`nginx:1.27-alpine`) | Alpine 3.21.3, flagged end of support | 3 | 74 | 109 | 49 | High/Critical in brotli-libs, c-ares, curl, libcrypto3/libssl3, libexpat, libpng, libxml2, libxslt, musl, nghttp2, pcre2, tiff, zlib |

`trivy fs` reports that both Dockerfiles run as root and have no `HEALTHCHECK`; semgrep
(`dockerfile.security.missing-user-entrypoint`) flags the API Dockerfile (already R-20).

**Hypothesis**: the web container serves static files, so exploitability depends on which
libraries nginx loads (OpenSSL, pcre2, zlib are loaded); rate High until a supported base is used.
The API image will stop receiving .NET 8 runtime patches (F-02).

**Fix**: move the web final stage to a supported, fully qualified nginx image pinned by digest
(T1.4 image work); rebuild the API image on .NET 10 in Phase 2; add `trivy image` to CI in
report mode (ADR-0005).

### F-32 Unqualified image names break Podman (New, Low)

**Fact**: `podman build -f web/Dockerfile` failed: short name `nginx:1.27-alpine` "did not resolve
to an alias and no unqualified-search registries are defined". Of the images this repository
uses, only `node` has a short-name alias in this host's
`/etc/containers/registries.conf.d/shortnames.conf`; none is defined for nginx, mongo, redis or
clamav. `docker-compose.yml` uses `mongo:7.0`, `redis:7.2-alpine` and
`clamav/clamav:1.4` the same way. Workaround used: pull `docker.io/library/<name>:<tag>` first
(see LOCAL_VERIFICATION runbook).

**Fix**: use fully qualified names (`docker.io/library/...`) in Dockerfiles, Compose and CI.

### F-33 GitHub Actions pinned by mutable tag (New, Low)

**Fact**: semgrep `github-actions-mutable-action-tag` on `.github/workflows/ci.yml` lines 14, 17,
41, 44, 110, 113, 118, 165 (`actions/checkout@v7`, `setup-dotnet@v5`, `setup-node@v6`,
`upload-artifact@v4`).

**Fix**: pin to full commit SHAs with a version comment, updated by Dependabot (T1.4).

### F-34 Members waiting for approval already have access (New, High)

**Fact** (code reading, 2026-12-22, found during T3.3; not reproduced by a test)
- `GroupService.JoinByInviteAsync` stores a member who needs approval as a `UserGroup` row with
  `IsApproved = false`.
- `MessageService.CanAccessConversationAsync` and the group send check test only `!IsBanned`, not
  `IsApproved`. So does `GroupService.IsActiveMember`, which guards `GetGroupAsync` and therefore
  `ChatHub.JoinGroup`.

**Impact**: anyone with an invite link to a group that requires approval can read its history, join
its realtime broadcasts and probably send, before an administrator approves them.

**Fix**: require `IsApproved` in these checks, with tests for a pending member. Not part of T3.3;
backlog PENDING-MEMBER-ACCESS.

**Status (2026-12-22)**: fixed in PENDING-MEMBER-ACCESS (session 16; D-32). Tests confirmed the
finding first: a pending member could read, react, send, be mentioned, get pushes, read the pins,
join the SignalR group and be promoted or made owner. `IsApproved` is now required for all of
these, for member counts, and for every action that depends on the Admin role. Two related paths were closed too:
unbanning someone who was pending before the ban no longer creates a conversation row, and joining
by invite answers a pending member with the preview data plus identifiers and basic group fields
(no members or settings).
Pending members can still withdraw the request, and can be approved, rejected, removed or banned.
Rows left from before the fix (a pending member who was banned and unbanned has a conversation row,
and rejecting the request does not remove it) give nothing since session 33 (PENDING-LEGACY-ROWS, D-57): the conversation entry and list, message
search, delivery of missed messages, the SignalR group on connect and the live events skip them.
Residual: a pending member who was made owner before the fix keeps the owner actions (settings,
roles, transfer, delete), which check only `Group.OwnerId`; `scripts/count_legacy_member_rows.sql`
counts such owners, and an administrator can approve them.

### F-35 A channel ban does not end a subscription (New, High)

**Fact** (from the QA of PR 106; reproduced by failing tests in session 20):

- `MessageService.CanAccessConversationAsync` accepted a `UserChannels` row on its own, and
  `GroupService.BanMemberAsync` did not remove that row.
- `ChannelService.SubscribeAsync` had no ban check and created the conversation row again, which
  also puts the user back into the SignalR group on the next connect.

**Impact**: a banned member who was subscribed could still read the channel, react, and edit or
delete own posts.

**Status (2026-12-22)**: fixed in CHANNEL-BAN-SUBSCRIPTION. A ban overrides a subscription in the
access check, so rows left by older bans give no access either; a banned user cannot subscribe or
add views; a ban removes the subscription and lowers `SubscriberCount`. An unbanned member has
access again as a member and can subscribe again. A user who was banned and subscribed again before
the fix, or whose subscribe request ran at the same moment as the ban (no lock), can still have a
conversation row. Since session 33 (BANNED-LEGACY-ROWS, D-57) it gives nothing: the conversation
entry and list, message search, missed messages, the realtime group on connect and the live events
to participants skip it. The rows stay in the database; `scripts/count_legacy_member_rows.sql` counts them. A
user who is only a subscriber, without a membership row, cannot be banned (as before).

### Scanner results that add no new finding

- `trivy fs` (vuln, secret, misconfig): dependency results match F-01, F-02, F-12 (production
  npm tree only: axios, follow-redirects, react-router); no secrets.
- `osv-scanner scan source -r`: the same NuGet packages (direct references only; it reads
  `.csproj`, so transitive MessagePack is not seen) and 15 npm packages with advisories; the
  ones beyond trivy's production list are development-only (vite, brace-expansion, js-yaml,
  nanoid, source-map-js, minimatch and others), consistent with F-12.
- `semgrep` (registry packs `p/csharp`, `p/typescript`, `p/react`, `p/javascript`,
  `p/dockerfile`, `p/github-actions`, `p/secrets`; 156 rules, 277 tracked files): 9 findings,
  all listed under F-31 and F-33; no C# or TypeScript code finding. Limit: the community C#
  rules are few; this does not replace Roslyn security analyzers or CodeQL.
- Playwright E2E 20/20 passed against Podman services with the API running in its own image on
  the .NET 8.0.34 runtime, which partly closes the "tests only ran on .NET 10" limit in F-02.

## Positive controls re-confirmed

- Production configuration validation before any external connection (`StartupConfiguration`).
- JWT: issuer/audience/lifetime/signing key validated, zero clock skew; query-string token only
  accepted on `/hubs/chat`.
- OTP generated with a CSPRNG, compared in constant time, single use on success.
- Access token held in memory in the SPA; refresh token in an HttpOnly cookie.
- Upload pipeline: size/extension limits, signature checks for non-image media, ClamAV in
  Production, `nosniff`, forced download for documents.
- No `dangerouslySetInnerHTML`, `innerHTML` or `eval` in `web/src`.
- Authorization re-checked in services for message access/sending.
- `TestingSupportController` returns 404 outside Development/Testing (tested). Note: CI E2E runs
  the API in Development, so never deploy with `ASPNETCORE_ENVIRONMENT=Development`.
