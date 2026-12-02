# Social Development Messaging Platform

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=111111)](https://react.dev/)
[![TypeScript](https://img.shields.io/badge/TypeScript-Strict-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-2022-CC2927?logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![MongoDB](https://img.shields.io/badge/MongoDB-7.0-47A248?logo=mongodb&logoColor=white)](https://www.mongodb.com/)
[![Redis](https://img.shields.io/badge/Redis-7.2-DC382D?logo=redis&logoColor=white)](https://redis.io/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)](https://docs.docker.com/compose/)

Real-time messaging platform built with ASP.NET Core, SignalR, React, SQL Server, MongoDB, and Redis. The application supports one-to-one chat, media messaging, offline queueing, reactions, group administration, invite links, channels, read receipts, and scalable realtime delivery.

The repository is hosted on both
[GitHub](https://github.com/duochou042004/Social-development) and
[GitLab](https://gitlab.com/duochou042004/Social-development). GitHub remains the
local `origin`; the GitLab counterpart is intended for GitLab CI/CD and is normally
configured as the `gitlab` remote.

## Current Scope

The repository currently implements the Phase 1, Phase 2, and Phase 3 messaging scope:

- Authentication with email OTP, an in-memory JWT access token, and an HttpOnly
  refresh-token cookie.
- One-to-one conversations with realtime SignalR delivery.
- Media messaging for image, video, voice, file, GIF, and stickers.
- Message editing, deletion, forwarding, replies, reactions, search, and offline retry.
- Group chat with owner/admin/member roles, invite links, member management, system messages, mute/ban, advanced settings, pinned messages, mentions, and group read receipts.
- Channels with public discovery, subscriptions, one-way publishing, reactions, forwarding, and view tracking.
- Standards-based VAPID Web Push for offline browser notifications, with
  explicit opt-in, expired-subscription cleanup, and email fallback.
- Redis SignalR backplane for cross-instance group fan-out. Direct user routing,
  presence and push suppression are still process-local and single-connection per
  user, so multi-tab/multi-instance behavior is limited (see
  `docs/modernization/AUDIT_FINDINGS.md`, F-08).

## Architecture

```text
Social-development
├── src/MessagingApp.Api        ASP.NET Core Web API and SignalR hub
│   ├── Controllers             REST API endpoints
│   ├── Hubs                    SignalR realtime gateway
│   ├── Services                Application services
│   ├── Models                  SQL and MongoDB models
│   ├── Data                    EF Core and Mongo contexts
│   └── Migrations              SQL Server migrations
├── web                         React 19 and TypeScript frontend
│   ├── src/components          Shared UI components
│   ├── src/contexts            Auth and chat state providers
│   ├── src/pages               Route-level pages
│   ├── src/services            API, SignalR, IndexedDB, offline queue
│   └── src/types               Shared TypeScript contracts
├── docs                        Phase requirements and project notes
├── scripts                     Database initialization scripts
└── docker-compose.yml          Local SQL, MongoDB, Redis, MinIO, optional ClamAV
```

## Technology Stack

| Layer | Technology |
| --- | --- |
| Backend | ASP.NET Core 8, SignalR, Entity Framework Core |
| Frontend | React 19, TypeScript, Vite |
| Realtime | SignalR WebSocket with Redis backplane |
| Relational data | SQL Server 2022 |
| Message store | MongoDB 7 |
| Media storage | S3-compatible object storage in Production; filesystem or MinIO locally |
| Upload security | Signature/container inspection plus ClamAV in Production |
| Local infrastructure | Docker Compose |
| Authentication | JWT bearer tokens and refresh tokens |
| Offline support | IndexedDB-backed outgoing message queue |
| Notifications | SignalR in-app delivery, VAPID Web Push, Brevo email fallback |

## Requirements

- .NET SDK 10. The API still targets .NET 8 (out of support since 2026-11-10; migration to
  .NET 10 LTS is planned in `docs/modernization/ROADMAP.md`), but the test project targets
  .NET 10, so a full solution build and test run needs the .NET 10 SDK (pinned by
  `global.json`; the .NET 8 runtime is still needed to run the API).
- Node.js 24 LTS (pinned by `.nvmrc`, `engines` in `web/package.json`; Node 20 reached end of
  life on 2026-04-30).
- Docker and Docker Compose.
- Git.

## Local Development Setup

### 1. Clone and select the development branch

```bash
git clone https://github.com/duochou042004/Social-development.git
cd Social-development
git checkout develop
git remote add gitlab https://gitlab.com/duochou042004/Social-development.git
```

### 2. Start infrastructure

```bash
docker compose up -d
docker compose ps
```

The compose stack starts:

- SQL Server on `localhost:1433`.
- MongoDB on `localhost:27017`.
- Redis on `localhost:6379`.
- MinIO S3 API on `localhost:9000` and console on `localhost:9001`.

All published ports are bound to `127.0.0.1` (loopback), so the stack is not reachable from
other machines. Remote access needs an explicit change to the `ports` entries plus a firewall,
TLS and non-default credentials; do not commit such a change.

ClamAV is intentionally an opt-in local profile because loading its signature
database requires substantial memory. To exercise the Production upload
security path locally:

```bash
docker compose --profile media-security up -d clamav

MalwareScanning__Enabled=true \
MalwareScanning__Host=localhost \
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj
```

The Compose port is bound to `127.0.0.1` only. Do not expose clamd's
unauthenticated, unencrypted TCP port to an untrusted network.

### 3. Run backend

```bash
dotnet restore MessagingApp.sln
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj
```

The API starts at `http://localhost:5071` in the default development profile. EF Core migrations are applied automatically at startup.

### 4. Run frontend

```bash
cd web
npm install
npm run dev
```

The frontend runs through Vite and connects to the backend API at the origin in
`VITE_SERVER_URL` (see `web/.env.example`), defaulting to `http://localhost:5071`.

## Configuration and Secrets

The committed `appsettings.json` holds development-only defaults so the stack runs
locally with no extra setup. Real secrets must never be committed.

- Local overrides go in `src/MessagingApp.Api/appsettings.Development.json` (gitignored).
  Use `src/MessagingApp.Api/appsettings.Example.json` as a template.
- `appsettings.Production.json` clears all development endpoints and secrets;
  the deployment environment must supply the required replacements.
- In other environments, supply secrets as environment variables using the `__`
  separator, e.g. `JwtSettings__Secret`, `ConnectionStrings__SqlServerConnection`,
  `BrevoSettings__ApiKey`. See `.env.example`.
- Configure the browser-reachable API origin with `Deployment__PublicBaseUrl`
  and exact credentialed web origins with `Deployment__CorsAllowedOrigins`
  (semicolon-separated when more than one origin is needed).
- Production requires `MediaStorage__Provider=S3`, a pre-provisioned private
  bucket, and either explicit S3 credentials or the platform's default AWS
  credential chain. See `docs/guides/DEPLOYMENT_CONFIGURATION.md`.
- Production also requires `MalwareScanning__Enabled=true` and a private ClamAV
  clamd endpoint. Every accepted upload must pass scanning before an object or
  SQL ownership row is created; scanner outages fail closed with a retryable
  `503`.
- Production requires a VAPID identity and key pair in `WebPush__Subject`,
  `WebPush__PublicKey`, and `WebPush__PrivateKey`. Generate and configure them
  using [`docs/guides/WEB_PUSH_CONFIGURATION.md`](docs/guides/WEB_PUSH_CONFIGURATION.md).
- Production startup rejects HTTP/loopback origins, wildcard hosts, placeholder
  database credentials, missing Brevo/Web Push settings, and weak/default JWT
  settings before migrations or external connections begin.
- `BrevoSettings:ApiKey` (used to email OTP codes) is read from configuration/environment
  only. Without it, Development logs the code instead of sending it; Production
  refuses to start. The frontend server origin is configured via
  `VITE_SERVER_URL`.

The complete Production checklist is in
[`docs/guides/DEPLOYMENT_CONFIGURATION.md`](docs/guides/DEPLOYMENT_CONFIGURATION.md).

## Verification Commands

Run these commands before opening a pull request or merging into `develop`
(a Release build also needs the Six Labors license key in `SIXLABORS_LICENSE_KEY`; see
`docs/runbooks/LOCAL_VERIFICATION.md`):

```bash
dotnet build MessagingApp.sln
dotnet test tests/MessagingApp.Tests/MessagingApp.Tests.csproj
cd web
npm run lint
npx tsc -b
npm run build
```

The full sequence, including dependency audits and E2E, is in
[`docs/runbooks/LOCAL_VERIFICATION.md`](docs/runbooks/LOCAL_VERIFICATION.md).

GitHub Actions and GitLab CI run the same backend, frontend, and full-stack
Playwright gates. GitLab's pipeline is defined in `.gitlab-ci.yml`.

Recommended runtime smoke tests:

- Register at least three users through OTP.
- Create a group with multiple members and verify realtime conversation creation.
- Edit group info, add/remove members, create invite link, join by invite, mute/ban, and pin messages.
- Send group messages with mentions and verify read receipts.
- Create a channel, subscribe from another account, publish posts, react, forward, and track views.
- Confirm unauthorized users cannot read or send messages in groups/channels they do not belong to.

## Key API Areas

### Authentication

- `POST /api/auth/send-otp`
- `POST /api/auth/register`
- `POST /api/auth/login`
- `POST /api/auth/refresh-token`
- `POST /api/auth/logout`

### Conversations and Messages

- `GET /api/conversations`
- `POST /api/conversations`
- `DELETE /api/conversations/{id}` (hide for the current user)
- `GET /api/messages/{conversationId}`
- `GET /api/messages/{conversationId}/search`
- `POST /api/messages/{messageId}/react`
- `POST /api/messages/{messageId}/forward`

### Groups

- `POST /api/groups`
- `GET /api/groups/{id}`
- `PUT /api/groups/{id}`
- `DELETE /api/groups/{id}`
- `GET /api/groups/{id}/members`
- `POST /api/groups/{id}/members`
- `DELETE /api/groups/{id}/members/{userId}`
- `PUT /api/groups/{id}/members/{userId}/role`
- `POST /api/groups/{id}/members/{userId}/mute`
- `POST /api/groups/{id}/members/{userId}/ban`
- `POST /api/groups/{id}/invite-links`
- `GET /api/groups/{id}/pins`
- `POST /api/groups/{id}/pins`

### Invite Links

- `GET /api/invite/{token}`
- `POST /api/invite/{token}/join`

### Browser Notifications

- `GET /api/notifications/web-push/configuration`
- `GET /api/notifications/web-push/subscriptions`
- `POST /api/notifications/web-push/subscriptions`
- `DELETE /api/notifications/web-push/subscriptions`

### Channels

- `POST /api/channels`
- `GET /api/channels/explore`
- `GET /api/channels/search?q={query}`
- `POST /api/channels/{id}/subscribe`
- `DELETE /api/channels/{id}/subscribe`
- `POST /api/channels/{id}/posts`
- `POST /api/channels/{id}/posts/{postId}/view`

## SignalR Hub

Hub endpoint:

```text
http://localhost:5071/hubs/chat
```

Client methods:

- `SendMessage(request)`
- `SendMediaMessage(conversationId, mediaUrl, type, thumbnailUrl, metadata, replyToMessageId, tempId)`
- `EditMessage(messageId, newContent)`
- `DeleteMessage(messageId, deleteForEveryone)`
- `AddReaction(messageId, emoji)`
- `RemoveReaction(messageId, emoji)`
- `ForwardMessages(messageId, toConversationIds, comment)`
- `TypingIndicator(conversationId, isTyping)`
- `MessageRead(messageId, conversationId)`
- `MarkConversationAsRead(conversationId)`
- `JoinGroup(groupId)`
- `LeaveGroup(groupId)`

Realtime events:

- `ReceiveMessage`
- `MessageSent`
- `MessageStatusUpdated`
- `ConversationMarkedAsRead`
- `MessageEdited`
- `MessageDeleted`
- `ReactionUpdated`
- `ConversationAdded`
- `GroupUpdated`
- `MemberAdded`
- `MemberRemoved`
- `MessagePinned`
- `MessageUnpinned`
- `GroupMessageSent`
- `ChannelPostPublished`
- `PostViewed`

## Data Model Summary

SQL Server stores identities, conversations, group/channel metadata, memberships, roles, invite links, pinned messages, refresh tokens, and sticker packs.

MongoDB stores message documents, including media metadata, replies, reactions, mentions, pinned status, system message metadata, channel view counts, and read receipt user IDs.

Redis is used as the SignalR backplane so multiple API instances can fan out realtime events consistently.

## Git Workflow

Development must follow the repository branching strategy:

```bash
git checkout develop
git pull --ff-only origin develop
git checkout -b feature/descriptive-feature-name
```

Use Conventional Commits:

- `feat:` for new features.
- `fix:` for bug fixes.
- `refactor:` for code restructuring.
- `chore:` for maintenance.
- `docs:` for documentation updates.

Feature branches are merged back to `develop` only after backend build, frontend lint, frontend build, and functional smoke tests pass.

## Troubleshooting

### Containers are not healthy

```bash
docker compose ps
docker compose logs sqlserver
docker compose logs mongodb
docker compose logs redis
```

### Reset local infrastructure data

```bash
docker compose down -v
docker compose up -d
```

### Backend cannot connect to SQL Server

- Confirm `messaging-sqlserver` is healthy.
- Wait for the SQL healthcheck to pass before starting the API.
- Confirm the connection string in `src/MessagingApp.Api/appsettings.json` matches Docker credentials.

### MongoDB search or message retrieval behaves unexpectedly

- Confirm MongoDB is healthy.
- Restart the API so Mongo indexes are created during startup.
- Check `src/MessagingApp.Api/Data/MongoDbContext.cs` for index definitions.

## Documentation

- [Modernization assessment (2026-11-30): baseline, findings, upgrade matrix, roadmap](docs/modernization/README.md)
- [Architecture decision records](docs/adr/README.md)
- [Agent and contributor rules](AGENTS.md)
- [Current technical review](docs/PROJECT_REVIEW.md)
- [Prioritized development plan](docs/DEVELOPMENT_PLAN.md)
- [Risk and issues register](docs/RISK_AND_ISSUES.md)
- [Current architecture](docs/ARCHITECTURE.md)
- [Production configuration](docs/guides/DEPLOYMENT_CONFIGURATION.md)
- [Web Push configuration](docs/guides/WEB_PUSH_CONFIGURATION.md)
- [Giphy integration](docs/guides/GIF_INTEGRATION_SETUP.md)
- [Phase 1 MVP](docs/requirements/messaging-mvp-doc.md)
- [Phase 2 Media and Interactions](docs/requirements/messaging-mvp-doc2.md)
- [Phase 3 Groups and Channels](docs/requirements/messaging-mvp-doc3.md)

Superseded assessments and development transcripts are retained under
`docs/history/` for traceability.

## License

Released under the [MIT License](LICENSE).
