# Architecture

> Current-state architecture for `develop@eb84105` (2026-08-15). This describes what exists, including important boundaries and limitations; it is not a target-state rewrite proposal.
>
> Revalidated 2026-11-30 against `develop@8c6fe40` (no code change). Corrections are in
> "Revalidation notes" at the end. The proposed target state is in
> [modernization/STRATEGY_AND_TARGET_ARCHITECTURE.md](modernization/STRATEGY_AND_TARGET_ARCHITECTURE.md).

## System context

```mermaid
flowchart LR
    Browser["React SPA<br/>Vite + TypeScript"] -->|"HTTPS REST<br/>JWT bearer + refresh cookie"| API["ASP.NET Core API"]
    Browser <-->|"SignalR WebSocket<br/>JWT query token"| Hub["ChatHub"]
    Hub --- API
    API --> SQL["SQL Server<br/>identity, membership, tokens,<br/>media ownership"]
    API --> Mongo["MongoDB<br/>messages"]
    API --> Redis["Redis<br/>OTP cache + SignalR backplane"]
    API --> Objects["Filesystem / S3<br/>media objects"]
    API --> ClamAV["ClamAV<br/>upload scan"]
    API --> Brevo["Brevo<br/>OTP + fallback email"]
    API --> Push["Browser push services<br/>VAPID Web Push"]
    API --> Giphy["Giphy API"]
    SW["Service worker"] <-->|"Push API"| Push
    SW --> Browser
```

The application is a modular monolith: one ASP.NET Core process exposes REST, SignalR, health endpoints, scheduled publishing, media proxying, and external-provider clients. The frontend is one React SPA.

## Runtime entry points

### API

`src/MessagingApp.Api/Program.cs`:

1. handles the special VAPID-key generation command;
2. reads and validates deployment/storage/scanner/JWT/Brevo/Web Push configuration;
3. registers controllers, validation, ProblemDetails, health checks, SQL/Mongo/Redis, services, storage/scanner implementations, SignalR, rate limits, and CORS;
4. configures exception handling, request logging, HTTPS redirection, static files, CORS, auth, rate limiting, routes, hub, and health endpoints;
5. creates Mongo indexes, applies EF migrations, and seeds stickers outside `Testing`;
6. runs the web host.

HTTP entry points are controllers under `Controllers/`. Realtime commands enter through `Hubs/ChatHub.cs`. Scheduled channel publication runs in `ChannelPostSchedulerHostedService`.

### SPA

`web/src/main.tsx` mounts `App` under React StrictMode and an error boundary.

`web/src/App.tsx` composes:

```text
QueryClientProvider
└── BrowserRouter
    └── AuthProvider
        └── ChatProvider
            └── lazy route tree
                ├── /login
                ├── /register
                ├── /chat
                ├── /profile[/userId]
                ├── /settings
                └── /join/:token
```

`AuthContext` restores sessions through the HttpOnly refresh cookie and keeps the access token in memory. `ChatContext` owns the core conversation/message state, delegates mutation behavior to `useChatActions`, binds realtime events through `useSignalRChatEvents`, and starts offline synchronization through `useOfflineSync`.

## Backend layers

```mermaid
flowchart TD
    REST["Controllers"] --> Services["Application services"]
    RT["ChatHub"] --> Services
    Worker["Scheduled-post worker"] --> Services
    Services --> EF["MessagingDbContext / EF Core"]
    Services --> MDB["MongoDbContext / Mongo Driver"]
    Services --> Providers["Storage, scanner, email, push"]
    REST -. error safety net .-> Problem["GlobalExceptionHandler"]
```

This is conventional Controller/Hub → Service → Data/Provider layering inside a single project. It is not Clean Architecture/CQRS despite `.github/copilot-instructions.md`; that is acceptable at the present size if dependencies and responsibilities are kept explicit.

Key service responsibilities:

| Service | Responsibility |
| --- | --- |
| `AuthService` / `OtpService` / `JwtService` | OTP validation, user creation/login, access and refresh token lifecycle |
| `UserService` | Profiles, privacy settings, avatars, last-seen |
| `ConversationService` | One-to-one creation, list/detail projections, archive/unread counters |
| `MessageService` | Mongo message commands/queries, authorization, receipts/views, reactions, search, notification dispatch |
| `GroupService` / `GroupPermissions` | Group lifecycle, roles, moderation, settings, invites, pins |
| `ChannelService` | Channel creation, discovery, subscription, posts/views |
| `MediaService` | Upload validation/scanning, object persistence, ownership rows, range delivery metadata, deletion |
| `PushNotificationService` | Aggregation, online suppression, Web Push delivery, email fallback |
| `WebPushSubscriptionService` | Browser subscription validation/storage/removal |
| `ConnectionRegistry` / `RedisConnectionRegistry` | Presence: set of connections per user, in process without Redis (T3.2), shared by all API nodes when Redis is configured (T3.2b); events route via `Clients.User` |

## Data ownership

### SQL Server

EF Core entities in `Data/MessagingDbContext.cs`:

- `Users`
- `Conversations`, `UserConversations` (read for access through `ActiveUserConversations`, which skips rows left by banned, pending or rejected members, D-57)
- `Groups`, `UserGroups`, `GroupSettings`, `GroupInviteLinks`
- `Channels`, `UserChannels`
- `PinnedMessages`
- `RefreshTokens`
- `StickerPacks`, `Stickers`, `UserStickerPacks`
- `MediaAssets`
- `WebPushSubscriptions`

SQL owns identity, relationships, authorization membership, roles/settings, refresh sessions, notification subscriptions, and durable media ownership.

### MongoDB

`Models/Message.cs` stores:

- conversation/group/sender IDs;
- content, type, media/reply metadata;
- reactions, mentions, pin/system/forward flags;
- global status plus per-user delivered/viewed/deleted arrays;
- scheduling and timestamps.

`Data/MongoDbContext.cs` creates indexes for conversation/time, sender, status, text content, type, group/time, pin state, and mentions, and a unique partial index on sender and client message ID (`tempId`).

### Redis

- OTP values through `IDistributedCache` with five-minute expiry.
- SignalR backplane for cross-node group/user transport when configured.
- Presence: one sorted set per user (`messaging-presence:{userId}`) of connection IDs scored by
  expiry on the Redis clock. The node holding a connection renews it every 30 seconds; it expires
  after 90 seconds without renewal, so connections of a crashed node suppress push for at most that long.
- Redis is optional; without it, OTP storage, SignalR and presence are process-local.

If a configured Redis is unavailable, each node answers presence from its own connections only
(users on other nodes look offline: they get a push, but miss the realtime events that are sent only
to online users); the next heartbeat after recovery restores the shared state.

### Object storage

New uploads are stored under a user/asset key in filesystem or S3-compatible storage. SQL `MediaAssets` records own stable UUID URLs, MIME/size, object keys, optional thumbnail, owner, and soft-delete state.

Legacy uploads remain under static `/media/...` paths and use filename-derived ownership rules.

## Main flows

### Authentication

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as AuthController
    participant C as Redis/cache
    participant E as Brevo
    participant S as SQL Server

    B->>A: POST /auth/send-otp (email)
    A->>C: Store random OTP with TTL
    A->>E: Deliver OTP email
    B->>A: POST /auth/register or /login (email + OTP)
    A->>C: Validate and consume OTP
    A->>S: Create/load user + store refresh token digest
    A-->>B: Access token in JSON
    A-->>B: Refresh token in HttpOnly cookie
    B->>A: POST /auth/refresh-token (cookie)
    A->>S: Revoke old + store digest of rotated token
    A-->>B: New access token + rotated cookie
```

SQL Server holds only the SHA-256 digest of a refresh token. All tokens of one login share a `FamilyId`. Of several requests with the same token one succeeds; using a rotated token again after 10 seconds, logging out, or a new sign-in in the same browser, revokes the whole family. Within the 10 seconds the request is only refused (401, cookie kept), because another tab may have rotated the token. Tabs take a Web Lock for refresh, login and register, so the requests that replace the cookie run one after another. `RefreshTokenCleanupHostedService` deletes expired rows every hour.

The access token is held only in `authToken.ts` memory. Axios adds it to API requests. SignalR obtains it through `accessTokenFactory`.

### Realtime message send

```mermaid
sequenceDiagram
    participant B as Sender SPA
    participant H as ChatHub
    participant M as MessageService
    participant DB as Mongo + SQL
    participant R as Recipient clients
    participant P as Push/email

    B->>B: Add optimistic message, store it in the send queue
    B->>H: Invoke SendMessage (tempId)
    H->>M: Authorize + create
    M->>DB: Insert Mongo message
    M->>P: Best-effort notifications
    H-->>B: MessageSent/status events
    H->>DB: Increment SQL unread counters
    H-->>R: Realtime event(s)
    H->>DB: Mark delivered per recipient
    H-->>B: SendAck (result of the invocation)
    B->>B: Remove the message from the send queue
```

Important current limitation: this is not a durable atomic pipeline. Mongo insert, SQL unread updates, recipient fan-out, delivery status, and push are independent steps. The sender does get an acknowledgement once the message is stored, and a retry with the same `tempId` returns the stored message (T3.5).

### Outgoing send queue

1. `useChatActions` adds an optimistic UI item and stores every message in IndexedDB with its user ID.
2. `sendQueue.ts` sends stored messages while the hub is connected: after a write, on every
   (re)connect, and when a retry is due.
3. A message leaves the queue only on its own `SendAck` with status `sent`. Bounded retries end in a
   failed state with Retry and Discard.
4. `useOfflineSync` shows each message's state and the connection state (`ConnectionBanner`).

The queue is local to the browser. Details: "Delivery semantics" in
`docs/modernization/FEATURE_MAP_AND_CONTRACTS.md`.

### Incoming/pending delivery

On SignalR connection, `ChatHub.OnConnectedAsync`:

1. records the user/connection;
2. joins all SQL conversation groups;
3. queries up to 500 Mongo messages from the last 30 days not present in that user’s `DeliveredTo`/`ViewedBy`;
4. emits them to the caller and updates delivery state.

The one-connection registry is the main mismatch with multi-device/horizontal behavior.

### Media upload and delivery

```mermaid
flowchart LR
    Upload["Authenticated multipart upload"] --> Validate["Size + extension + signature/container validation"]
    Validate --> Scan["ClamAV scan"]
    Scan --> Store["Filesystem/S3 object"]
    Store --> Row["SQL MediaAsset ownership row"]
    Row --> URL["Stable /api/media/assets/{uuid} URL"]
    URL --> Range["Anonymous GET/HEAD + byte range proxy"]
```

Documents are forced to download and responses use `nosniff`. Production requires S3 and ClamAV. Anonymous reads intentionally treat UUID URLs as capabilities.

### Scheduled channel posts

1. an authorized channel owner/admin creates a message with `IsScheduled=true`;
2. the background service polls Mongo every 30 seconds;
3. a conditional update claims/publishes due messages; the post of an author who is banned or no longer an owner/admin by then is canceled instead: it stays hidden and is not due again (D-49, D-55, D-56);
4. SQL channel counters are updated;
5. SignalR broadcasts `ChannelPostPublished`.

The conditional Mongo update prevents duplicate publication by multiple workers, but the Mongo publish, SQL counter, and broadcast are not atomic.

### Web Push

The SPA explicitly requests notification permission in Settings, registers a service worker/Push API subscription, and stores it through authenticated notification endpoints. Server delivery:

1. aggregates bursts for five seconds by user/conversation;
2. suppresses push when `IConnectionRegistry` says the user is online on any node;
3. fans out VAPID pushes to subscriptions;
4. removes expired endpoints;
5. uses Brevo email if no browser delivery succeeds.

Without Redis, or while it is unavailable, suppression covers only the connections of the deciding node.

## Authorization boundaries

- Controllers for users, conversations, messages, groups, channels, media upload/delete, stickers, GIFs, and notifications require JWT authorization.
- `InviteController.GetPreview` is public; join is authorized.
- Media asset GET/HEAD is anonymous by design.
- `TestingSupportController` returns OTPs only in `Development` or `Testing`; it returns 404 elsewhere.
- `ChatHub` is authorized and service methods re-check conversation/group membership for many operations.

Known weak boundaries are documented in `RISK_AND_ISSUES.md`: client-controlled trusted message fields/mentions, public profile PII, read-event fan-out, and untrusted proxy/rate-limit identity.

## Deployment topology

### Local

```text
Host processes:
  API :5071
  Vite SPA :5173

Compose:
  SQL Server :1433
  MongoDB :27017
  Redis :6379
  MinIO :9000/:9001
  ClamAV :3310 (optional profile)
```

### Production intent

- build API and nginx SPA images separately;
- supply all configuration through a secret/environment store;
- terminate TLS before API/web;
- use private SQL/Mongo/Redis/S3/ClamAV networks;
- require S3-compatible storage, active scanning, Brevo, and Web Push settings;
- scale SignalR through Redis.

Missing production pieces: trusted forwarded-header configuration, actual deployment manifests, controlled migration job, non-root/read-only container hardening, backups/recovery, centralized telemetry, and rollout/rollback automation.

## Cross-store consistency boundaries

| Operation | Stores/effects | Current protection | Residual risk |
| --- | --- | --- | --- |
| Create group/channel | SQL entities/memberships | SQL transaction | System Mongo message is best-effort afterward |
| Send message | Mongo message, SQL unread, push, SignalR | Authorization + sequential calls | Partial success/drift; no outbox |
| Scheduled publish | Mongo flag, SQL counters, SignalR | Conditional Mongo update | Counter/broadcast can fail after publish |
| Upload | object + SQL asset row | Compensating object deletion | Failed cleanup may orphan object |
| Delete asset | SQL soft hide + object delete + SQL row remove | Hide before cleanup | Retry depends on caller; no sweeper |
| Archive restore | SQL membership + realtime message | Atomic SQL update only | Event/state can race |

Recommended target pattern: keep current stores, add idempotent commands, an outbox for consequential side effects, and reconciliation metrics/jobs. A wholesale database or Clean Architecture rewrite is not required.

## Architecture guardrails for future work

1. Treat client input as commands, never persisted trusted state.
2. Use stable idempotency keys for every retryable mutation.
3. Derive authorization scope and target IDs server-side.
4. Represent per-user delivery/read state per user, not in a shared scalar.
5. Prefer SignalR user/group abstractions over process-local connection routing.
6. Paginate and batch before decomposing into more services.
7. Make cross-store side effects idempotent and observable.
8. Run schema migration separately from application startup.
9. Add modules incrementally behind tests; do not perform a framework-driven rewrite.
10. Document privacy choices for profiles, media, notifications, retention, and future encryption.

## Revalidation notes (2026-11-30)

Facts confirmed in code that refine the sections above:

- **Losing access empties the SignalR group** (T3.3, `modernization/AUDIT_FINDINGS.md` F-05).
  Connections join `conversation:{id}` in `ChatHub.OnConnectedAsync` and `JoinGroup`, which
  re-check membership after joining. After remove, leave, ban, rejection of a pending member,
  unsubscribe (except by an approved member, who keeps access; D-58) and group delete are
  committed, `ConversationGroupEvictor` takes all of the user's connections on every node out of the group (IDs from `IConnectionRegistry`). It is best effort:
  a failure is logged and does not undo the membership change. While Redis is unavailable, only
  connections on the node that handles the request are evicted. A channel subscriber who
  unsubscribes and subscribes again gets live posts only after reconnecting, like a new
  subscriber: `JoinGroup` does not admit channel subscribers.
- **One forward command.** REST `POST /api/messages/{id}/forward` and the hub methods `ForwardMessage` and
  `ForwardMessages` all use `MessageDeliveryService`, which also does the fan-out of `SendMessage` (F-14, fixed in T3.10).
- **Group messages are sent twice to online members** (group broadcast plus per-user
  `ReceiveMessage`); the SPA dedupes by message ID (F-27).
- Hub commands are limited per user and validated by `HubGuardFilter` (F-13, fixed in T3.6 part (b)).
- **Channel push recipients** are members and subscribers who still have the conversation row, are not banned and
  are not silenced by any of their settings (F-17, fixed in T3.10).
- **Image uploads are decoded by content, not extension**, so any ImageSharp-supported format,
  including TIFF, reaches the decoder (F-01).
- **Runtime.** The API targets .NET 10 LTS and runs on `aspnet:10.0` as the non-root
  `$APP_UID` user in its image (T2.2, closes the runtime split of F-02).
