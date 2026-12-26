# Feature Map and Contracts

> Derived from code on `develop@8c6fe40` (2026-11-30). Code is the source of truth; where the
> README or requirement documents differ, the gap is listed in section 5. These are the
> contracts the modernization must preserve unless a decision record changes them.

## 1. Feature map

| Feature | Requirement source | Backend | Frontend | Tests | Status |
| --- | --- | --- | --- | --- | --- |
| Email OTP register/login | Phase 1 (doc 1) | `AuthController`, `AuthService`, `OtpService`, `BrevoEmailSender` | `LoginPage`, `RegisterPage`, `AuthContext` | Unit + integration + E2E | Working; see F-03, F-10 |
| Session refresh / logout | Phase 1 | `refresh-token`, `logout`, HttpOnly cookie | `services/api.ts` interceptor, `authToken.ts` | Integration + E2E | Working; see F-10, F-11 |
| Profile, privacy, avatar, user search | Phase 1-2 | `UsersController`, `UserService` | `ProfilePage`, `PrivacySettings` | Integration | Working; public user fields and search: section 2 |
| One-to-one conversations | Phase 1 | `ConversationsController`, `ConversationService` | `ConversationSidebar`, `ChatPage` | Unit + integration + E2E | Working |
| Realtime messaging | Phase 1 | `ChatHub.SendMessage` | `signalr.ts`, `useSignalRChatEvents`, `useChatActions` | E2E only | Working; F-04 fixed (T3.1); F-08 fixed (T3.2, T3.2b); F-07 fixed (T3.5) |
| Delivery/read receipts, typing | Phase 1-2 | `ChatHub` `MessageRead`, `MarkConversationAsRead`, `TypingIndicator` | `ReadReceiptsModal`, `TypingIndicator` | E2E partial | Working; F-06 fixed (T3.4) |
| Edit / delete / reply / reactions | Phase 2 | `ChatHub`, `MessagesController`, `MessageService` | `MessageContextMenu`, `ReactionPicker` | Few unit | Working; F-15 fixed in T3.10 |
| Forwarding | Phase 2 | REST + 2 hub methods | `ForwardMessageModal` | `MessageForwardTests` | One command, T3.10 |
| Media (image/video/audio/file), albums | Phase 2 | `MediaController`, `MediaService`, storage, scanner | `MediaPicker`, players, `ImageViewer` | Unit + integration + E2E | Working; F-01 |
| Stickers, GIFs | Phase 2 | `StickersController`, `GifsController` | `StickerPicker`, `GifPicker` | Unit + integration + E2E | Working |
| Search in conversation | Phase 2 | `MessagesController.SearchMessages` (regex) | `MessageSearch` | None direct | Working; scan cost |
| Outgoing send queue (offline and disconnected hub) | Phase 2 | `SendAck` from the hub send methods | `sendQueue.ts`, `offlineQueue.ts`, `indexedDB.ts`, `useOfflineSync`, `ConnectionBanner` | Unit (`web/tests`) + E2E | Working; F-07 fixed (T3.5) |
| Browser notifications (Web Push + email fallback) | Phase 2-3 | `NotificationsController`, `PushNotificationService`, `WebPushSubscriptionService` | `browserNotifications.ts`, `service-worker.js`, `NotificationSettings` | Unit + integration + E2E | Working; channels F-17 |
| Per-user conversation archive | Later work | `ConversationsController.Delete`, `AddConversationArchiving` migration | Sidebar | E2E | Working |
| Groups: roles, members, approval, mute/ban, owner transfer, settings | Phase 3 | `GroupsController`, `GroupService`, `GroupPermissions` | `GroupManagementModal`, `CreateGroupModal`, `ChatPage` | Permissions unit + E2E | Working; F-05 fixed (T3.3); F-34 fixed |
| Invite links | Phase 3 | `InviteController`, `GroupService` | `InviteJoinPage` | E2E partial | Working; max-use race unverified |
| Pinned messages, mentions | Phase 3 | `GroupsController` pins, `ChatHub` mentions | `PinnedMessagesBanner` | E2E partial | Mentions member-only since T3.1 (F-04) |
| Channels: discovery, subscribe, posts, views, scheduled posts | Phase 3 | `ChannelsController`, `ChannelService`, `ChannelPostSchedulerHostedService` | `ExploreChannelsModal`, `CreateChannelModal` | E2E (scheduled posts) | Working; F-16, F-17; F-35 fixed |
| Health/readiness | Ops | `/health`, `/health/ready` | n/a | Integration | Working |
| Test-only OTP readout | E2E support | `GET /api/testing/last-otp` (Development/Testing only) | `web/e2e/support/auth.ts` | Unit + integration | Must stay environment-gated |

## 2. REST API surface (all `[Authorize]` unless noted)

| Area | Routes |
| --- | --- |
| Auth (anonymous) | `POST /api/auth/send-otp`, `register`, `login`, `refresh-token` (cookie), `logout` (cookie) |
| Users | `GET /api/users/me`, `PUT /api/users/me`, `GET /api/users/search?q=`, `GET /api/users/{id}`, `POST /api/users/avatar`, `PUT /api/users/me/privacy` |
| Conversations | `GET /api/conversations`, `GET /api/conversations/{id}`, `POST /api/conversations`, `DELETE /api/conversations/{id}` (archive for caller) |
| Messages | `GET /api/messages/{conversationId}?skip&limit`, `GET /api/messages/{conversationId}/search`, `PUT /api/messages/{messageId}`, `DELETE /api/messages/{messageId}?deleteForEveryone`, `POST`/`DELETE /api/messages/{messageId}/react`, `POST /api/messages/{messageId}/forward` |
| Groups | `POST /api/groups`; `GET`/`PUT`/`DELETE /api/groups/{id}`; members list/add/remove/role; `PUT owner`, `PUT settings`; mute/ban/unban; banned and pending members, approve/reject; invite-links create/delete; pins list/add/remove; `PUT notification-level` |
| Invite | `GET /api/invite/{token}` (anonymous preview), `POST /api/invite/{token}/join` |
| Channels | `POST /api/channels`, `GET /api/channels/{id}`, `GET explore`, `GET search`, `POST`/`DELETE {id}/subscribe`, `POST {id}/posts`, `POST {id}/posts/{postId}/view` |
| Media | `POST /api/media/upload-image`, `upload-images`, `upload-video`, `upload-audio`, `upload-file`; anonymous `GET`/`HEAD` asset and thumbnail by UUID; `DELETE /api/media/assets/{assetId}`; `DELETE /api/media/{*mediaPath}` (legacy) |
| Stickers | `GET packs`, `GET packs/{id}`, `GET packs/{packId}/stickers`, `GET my-packs`, `POST my-packs/add`, `DELETE my-packs/{packId}`, `PUT my-packs/reorder`, `POST packs` (Admin role), `POST stickers` (Admin role) |
| GIFs | `GET /api/gifs/search`, `GET /api/gifs/trending` (Giphy proxy) |
| Notifications | `GET /api/notifications/web-push/configuration`, `GET`/`POST`/`DELETE web-push/subscriptions` |
| Testing | `GET /api/testing/last-otp` (404 outside Development/Testing) |
| Health | `GET /health`, `GET /health/ready` (anonymous, rate-limit whitelisted) |

OTP limits (F-03, T3.6): an OTP accepts five attempts, counted per normalized email over
`register` and `login` together; after the fifth wrong code it is invalid and these
endpoints give their existing "invalid OTP" answers. A second `send-otp` for an email within 60
seconds sends no email: it answers 200 with another `message` while the earlier code is usable, and
429 `{ "message": ... }` otherwise. A successful code ends the wait; a failed delivery
(502, or 500 when the email sender throws) does not, and leaves no usable code. The answers do not depend on whether an account exists.

Public user data (F-09, T3.8, D-45): `GET /api/users/search`, `GET /api/users/{id}` for another user, and
the conversation fields `participants` and `otherUser` carry no `email` and no `phoneNumber`; these fields were
removed, not emptied. `lastSeenAt` is null when that user turned `showLastSeen` off. The own account
(`user` in the auth responses, `/api/users/me`, `/api/users/me/privacy`, and `/api/users/{id}` with the own ID)
keeps both fields. Search ignores spaces around the query, needs at least 2 characters without them, and matches a part of
the display name or a whole email (any letter case); it does not match a part of an email, or a phone number.

Joining by invite when approval is required (F-34): `POST /api/invite/{token}/join` still answers
200 with a `GroupDto`, now with the additive field `isPendingApproval: true`, an empty `members`
list and `settings: null`. Until an administrator approves, the group, its messages, pins and
`JoinGroup` are refused as for a non-member. The `ConversationAdded` event for such a request
carries the same object; in every other `GroupDto` the field is `false`.

Banned channel members (F-35): a ban also removes the channel subscription and lowers
`subscriberCount`. `POST /api/channels/{id}/subscribe` answers a banned user with the existing 400
`{ "message": "Cannot subscribe" }`. After an unban the user has member access again but is not
subscribed until they subscribe again (a ban from before this fix kept the subscription row, so
that user is still subscribed after the unban).

Unsubscribing as a channel member (D-58): `DELETE /api/channels/{id}/subscribe` by an approved member who is not
banned removes only the subscription, lowers `subscriberCount` and sets the member's `notificationLevel` to `None`.
The conversation stays in the list, live events go on and no `GroupRemoved` is sent. Subscribing again sets `None`
back to `All`. For a member who has no subscription the request changes nothing. For everybody else it takes the conversation away, as before.

Error shapes are mixed: `ProblemDetails` from the global handler and model validation, ad-hoc
`{ message }` / `{ error }` bodies from controller catch blocks (R-18).

## 3. SignalR contract (`/hubs/chat`, JWT via `access_token` query string)

Client-to-server methods: `SendMessage(SendMessageRequest)`, `SendMediaMessage(...)`,
`EditMessage`, `DeleteMessage`, `AddReaction`, `RemoveReaction`, `ForwardMessage`,
`ForwardMessages`, `TypingIndicator`, `MessageRead`, `MarkConversationAsRead`, `JoinGroup`,
`LeaveGroup`, `NotifyLogout`. `SendMessage` and `SendMediaMessage` return a `SendAck` (below);
the others return no payload, and their failures surface at most as a `MessageError` event;
`MarkConversationAsRead`, `MessageRead` and `TypingIndicator` fail silently.

Send acknowledgement (T3.5, F-07, ADR-0003; additive, older clients ignore the result):
`SendAck { clientMessageId, messageId, status, createdAt, error }`. `clientMessageId` repeats the
request's `tempId`, which stays the field name on the wire. `status` is `sent` only when the
message is stored, also when telling the recipients failed afterwards; otherwise `failed` (not
known to be stored) with
`error` `not_found`, `forbidden`, `invalid_request`, `unauthenticated` or `server_error`. Only
`server_error` is worth an automatic retry. A refused or failed send still raises `MessageError`,
now also for an unknown conversation. Clients should send a unique `tempId` (UUID) with every
message and repeat it on a retry: the server then returns the stored message, sends `MessageSent`
to the caller only, and does not notify recipients again. The key belongs to one sender and one
conversation; using it in another conversation is refused with `invalid_request`. A retry returns
the message as it is now (edited text, or the deleted placeholder). A sender who has lost the
conversation since the first attempt gets `not_found`, although that attempt was stored.

Limits and validation (T3.6, F-13): every client call passes `HubGuardFilter`. Per user, over all
connections and API nodes: 20 sends per 5 seconds, 10 forward calls per minute, 1000 read reports
(`MessageRead`, `MarkConversationAsRead`) per minute, 1000 `JoinGroup` and
`LeaveGroup` calls per 10 seconds, 200 other calls per 10 seconds. Accepted input:
content, edited text and forward comment up to 5000 characters, edited text not blank, reaction up to 32
characters, at most 50 targets per `ForwardMessages`, 100 mentions, `tempId` up to 128 characters, and
no missing message or target IDs. A refused call does nothing. The send methods answer with a failed `SendAck`:
`invalid_request` for bad input, `server_error` over a limit, so that existing clients retry it later.
They and the other methods also raise `MessageError`, except the three that fail silently.

Command results (T3.10, additive): `EditMessage`, `DeleteMessage`, `AddReaction`, `RemoveReaction` and `ForwardMessage`
return null, or the reason they were refused; `ForwardMessages` returns `{ error, refused }`, where `refused` lists the
requested IDs that did not get the message. The web client shows these results and does not use `MessageError`.
A refused target does not stop the others. Deleted and system messages cannot be forwarded. REST forward leaves
refused targets out of its answer, now raises the same realtime events, and accepts at most 50 targets and a comment of
5000 characters; REST reactions accept 32 characters, as the hub does.

Send command boundary (T3.1, F-04): `SendMessageRequest` no longer has `groupId`,
`isSystemMessage` or `systemMessageType`, and `isForwarded` is ignored when it comes from client
JSON; unknown JSON members are ignored, so older clients keep working. The server derives group,
system and forwarded fields. Accepted `type` values from clients: `text` (no media URLs),
`image`, `video`, `voice`, `file` (media URL must be `/api/media/assets/{id}` of an asset the
sender uploaded; thumbnail empty, that asset's `/thumbnail` or the video placeholder; the
server stores them as canonical URLs on `Deployment:PublicBaseUrl`, whatever host the client sent), `gif`
(HTTPS Giphy URL), `sticker` (a known sticker image URL). Anything else is rejected
(`MessageError` on the hub, 400 ProblemDetails on `POST /api/channels/{id}/posts`). Stored and
pushed mentions are limited to users who can access the conversation, and `MentionReceived` goes
only to conversation participants. System messages use the internal
`IMessageService.CreateSystemMessageAsync`.

Server-to-client events: `ReceiveMessage`, `MessageSent`, `MessageStatusUpdated`,
`ConversationMarkedAsRead`, `MessageViewersUpdated`, `MessageEdited`, `MessageDeleted`,
`ReactionUpdated`, `UserTyping`, `MentionReceived`, `MessageError`, `JoinedGroup`, `LeftGroup`,
`GroupMessageSent`, `ChannelPostPublished`, `PostViewed`, `ChannelUpdated`, `ConversationAdded`,
`GroupUpdated`, `GroupDeleted`, `GroupRemoved`, `GroupSettingsUpdated`, `GroupNotification`,
`MemberAdded`, `MemberRemoved`, `MessagePinned`, `MessageUnpinned`.

Delivery semantics today (facts, not intent):

- **Ordering**: per conversation by Mongo `CreatedAt` on read; realtime events are sent in
  handler order with no sequence number. Scheduled posts reset `CreatedAt` at publish.
- **Delivery**: at-most-once realtime push; missed messages are re-sent on next connect from
  `GetPendingMessagesForUserAsync` (last 30 days, max 500, by `DeliveredTo`/`ViewedBy`).
- **Idempotency**: a send is identified by sender and `tempId` (T3.5). The server looks for a
  stored message first, and the unique index `senderId_tempId_unique` stops two attempts that run
  at the same moment from both being stored (created at startup; missing while old duplicates
  exist, see `docs/runbooks/RELEASE_AND_ROLLBACK.md`). Sends without `tempId` are not deduplicated. The web client
  gives every message a UUID and repeats it on each automatic or manual retry.
- **Send queue (web client)**: every send is written to IndexedDB first, with its user ID, and
  removed only on a `SendAck` with status `sent` and the same `clientMessageId`. It is sent when the
  hub is connected; `navigator.onLine` is not used. A lost or missing acknowledgement, or
  `server_error`, is retried with backoff (1 s doubling to 30 s, with jitter), 5 attempts in all;
  any other error code fails at once. A failed message stays visible with Retry and Discard. A
  message waiting for its retry holds back later ones of the same conversation. Tabs share the
  queue, and one tab at a time sends (Web Locks).
- **Read state**: per-user `ViewedBy` decides what is unread; the global `Status` is only for the
  sender's ticks (T3.4, F-06). `MarkConversationAsRead` and an accepted `MessageRead` reset the
  caller's unread count for the whole conversation, so send `MessageRead` only for an open one. `MessageViewersUpdated`, `ConversationMarkedAsRead`,
  `MessageStatusUpdated` with `read`, and `PostViewed` are normally sent once per reader and message, and not
  at all when the reader has read receipts off or the message is not in the given conversation;
  such readers are also left out of `viewedBy` in message payloads. When two devices of one user read
  overlapping messages at the same time, a batch can repeat an ID: treat these events as idempotent. Clients should report reads
  whatever the setting is: the server applies it.
- **Reconnect**: the web client uses `withAutomaticReconnect`, and the same delays for the first
  connection: 12 attempts, 1 s doubling to 30 s with jitter (two to four minutes of waiting).
  Then it stops and shows a manual Reconnect; the browser's `online` event also starts it again.
  Groups are rejoined in `OnConnectedAsync`. A session refresh that returns another user (signed in
  from another tab) is refused, so queued messages are not sent under that user's name; the page goes to
  `/login` at once and refreshes no more.

## 4. Data ownership and contracts

| Store | Owns | Key invariants to preserve |
| --- | --- | --- |
| SQL Server (EF Core, 12 migrations) | Users, Conversations, UserConversations (unread, archive), Groups, UserGroups, GroupSettings, GroupInviteLinks, Channels, UserChannels, PinnedMessages, RefreshTokens, StickerPacks/Stickers/UserStickerPacks, MediaAssets, WebPushSubscriptions | Unique email (filtered), unique non-empty phone, one membership row per user/group/channel/conversation, unique invite token, unique storage key, unique push endpoint hash |
| MongoDB `messages` | Message documents (content, type, media, reply, reactions, mentions, flags, `DeliveredTo`, `ViewedBy`, `DeletedForUsers`, scheduling) | GUIDs stored with `GuidRepresentation.Standard`; indexes created at startup in `MongoDbContext.CreateIndexesAsync` (differs from `scripts/mongo-init.js`) |
| Redis (optional) | OTP codes (5 min), SignalR backplane, presence sets (90 s TTL, T3.2b) | Single-instance fallback when absent |
| Object storage (filesystem/S3) | Media objects under user/asset keys; legacy `/media/...` files | Stable `/api/media/assets/{uuid}` URLs are embedded in stored messages: any change to URL format is a data migration |

Cross-store consistency boundaries are tabulated in `docs/ARCHITECTURE.md`.

## 5. Documentation versus code gaps

| Document claim | Code reality | Action |
| --- | --- | --- |
| README: ".NET SDK 8 or newer" | Test project needs the .NET 10 SDK; .NET 8 is out of support | README updated in this change to state the real requirement |
| README badges: ".NET 8.0" | True for API target, not for tests | Leave until migration; noted |
| README: "scalable realtime delivery", "Redis SignalR backplane for horizontal realtime fan-out" | Group fan-out scales; direct sends, presence and push suppression were process-local (F-08), fixed by T3.2 and T3.2b | README updated in T3.2b |
| README hub method list | Omits `ForwardMessage`, `NotifyLogout`; event list omits several events | Section 3 above is authoritative |
| README verification commands | Omit tests and type-check that CI runs | README updated to point at the verification runbook |
| `.github/copilot-instructions.md`: Clean Architecture + CQRS, feature-based frontend, Testcontainers | Layered single project, file-type frontend folders, EF InMemory tests | Not an error in code; `docs/ARCHITECTURE.md` already records the deviation. [ADR-0001](../adr/0001-incremental-modernization-not-rewrite.md) records the decision to keep the pragmatic structure |
| `.github/copilot-instructions.md`: "do not create .md files unless asked" | This assessment was explicitly requested | Respected: docs created only under explicit request |
| Requirement doc 3 line 314: channel posts push | Subscribers were not targeted (F-17) | Approved by the owner (D-53); fixed in T3.10 |
| `docs/ARCHITECTURE.md` "Realtime message send" diagram | Forward paths differ (F-14); removed members stayed in SignalR groups (F-05), fixed by T3.3 | Added to ARCHITECTURE revalidation note |
| `web/README.md` | Generic Vite template | Replaced with application-specific content in this change |
| `scripts/mongo-init.js` | Older index set than runtime | Keep; reconcile in a later task |
| `docs/PROJECT_REVIEW.md` §7 "NuGet audit: no known vulnerable packages" | True on 2026-08-15, false on 2026-11-30 | Superseded-by note added |
