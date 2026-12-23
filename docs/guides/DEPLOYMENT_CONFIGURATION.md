# Production Configuration

The API intentionally ships with local-development values. When
`ASPNETCORE_ENVIRONMENT=Production`, startup validation runs before database
migrations or network connections and refuses placeholder, loopback, insecure,
or incomplete configuration. `appsettings.Production.json` clears inherited
development endpoints and credentials first, so Production uses only values
supplied by its environment or secret store.

## Required API settings

| Setting | Requirement |
| --- | --- |
| `AllowedHosts` | Semicolon-separated API host names; wildcard `*` is rejected |
| `Deployment__PublicBaseUrl` | Public HTTPS API origin, without a path |
| `Deployment__CorsAllowedOrigins` | Semicolon-separated public HTTPS web origins |
| `Deployment__TrustedProxies` | Optional; semicolon-separated IP addresses or CIDR networks of your reverse proxies (see below) |
| `MediaStorage__Provider` | `S3` (filesystem storage is rejected in Production) |
| `MediaStorage__ServiceUrl` | Optional HTTPS S3-compatible endpoint; omit for AWS S3 |
| `MediaStorage__Region` | S3 signing region |
| `MediaStorage__BucketName` | Pre-provisioned private media bucket |
| `MediaStorage__AccessKey` / `SecretKey` | Supply both, or omit both for the AWS credential chain |
| `MediaStorage__ForcePathStyle` | Usually `true` for S3-compatible providers; normally `false` for AWS S3 |
| `MediaStorage__AutoCreateBucket` | Must be `false` in Production |
| `MalwareScanning__Enabled` | Must be `true` in Production |
| `MalwareScanning__Host` / `Port` | Private ClamAV clamd endpoint; default port `3310` |
| `MalwareScanning__ConnectTimeoutSeconds` | Connection timeout from 1–60 seconds |
| `MalwareScanning__ScanTimeoutSeconds` | Per-upload scan timeout from 1–600 seconds |
| `MalwareScanning__MaxStreamSizeBytes` | Must cover the 100 MiB application upload limit and match clamd `StreamMaxLength` |
| `ConnectionStrings__SqlServerConnection` | Non-development SQL Server connection |
| `ConnectionStrings__MongoDbConnection` | Non-development MongoDB connection |
| `MongoDbSettings__DatabaseName` | MongoDB database name |
| `MongoDbSettings__MessagesCollectionName` | MongoDB message collection name |
| `JwtSettings__Secret` | Non-placeholder signing secret of at least 32 UTF-8 bytes |
| `JwtSettings__Issuer` | JWT issuer |
| `JwtSettings__Audience` | JWT audience |
| `BrevoSettings__ApiKey` | Brevo transactional-email API key |
| `BrevoSettings__SenderEmail` | Brevo-verified sender address |
| `BrevoSettings__SenderName` | Display name for outgoing mail |
| `WebPush__Subject` | Monitored `mailto:` address or public HTTPS VAPID subject |
| `WebPush__PublicKey` | URL-safe base64 VAPID public key |
| `WebPush__PrivateKey` | URL-safe base64 VAPID private key; keep in the secret store |
| `WebPush__TimeToLiveSeconds` | Push-service retention, from 0–2419200 seconds |
| `WebPush__AllowedEndpointHosts` | Semicolon-separated browser push-service hosts |

Redis remains optional. Without `ConnectionStrings__RedisConnection`, the API
uses process-local SignalR, OTP storage and OTP attempt counters and should
therefore run as a single instance only.

### Client address and scheme behind a reverse proxy

IP rate limits use the address of the socket peer. The API
reads `X-Forwarded-For` only when that peer is listed in
`Deployment__TrustedProxies`, and takes the last address in the chain that is not
itself a trusted proxy. `X-Real-IP` is no longer read.

**Behind a proxy, set this value before upgrading** and make the proxy send
`X-Forwarded-For` and `X-Forwarded-Proto`. Without it, all clients share the limits of the proxy address
(for example three OTP requests in five minutes for everyone); the API logs a
warning at startup in Production. List only addresses that you control: any host
in a listed network can choose the client address. Networks larger
than `/8` (IPv4) or `/7` (IPv6) are refused. Do not set
`ASPNETCORE_FORWARDEDHEADERS_ENABLED`: it trusts headers from every peer.

`X-Forwarded-Proto` is trusted from the same peers. The proxy that terminates TLS must
overwrite it with the scheme the client used (nginx: `proxy_set_header X-Forwarded-Proto $scheme;`),
and an inner proxy must pass it on. Appending instead can let the client choose the scheme. The value must be
`http` or `https`, also for WebSocket requests: the API does not treat `wss` as HTTPS. When the scheme is `https`:

- The refresh cookie is `Secure` and `SameSite=None`, so a web app on another site can restore its
  session. Over HTTP it is `SameSite=Lax` without `Secure`, and a cross-site web app is logged out on reload.
- Responses carry `Strict-Transport-Security: max-age=2592000` (30 days, this host only; never in
  Development or for `localhost`). Browsers then refuse plain HTTP for the API host for that time, also after a rollback.
  Only a 500 from an unhandled exception lacks the header.

Let the proxy redirect HTTP to HTTPS. The API redirects by itself only when it knows an HTTPS port, for
example from `ASPNETCORE_HTTPS_PORT=443`; that then also redirects health probes sent directly over HTTP.

### IP rate limits

The rules are in the section `IpRateLimiting` of `appsettings.json`. Each rule counts per client
address, HTTP method and path in a fixed window, so the general rule (100 requests per minute)
applies to every endpoint on its own. A refused request gets 429 with `Retry-After`. With
`ConnectionStrings__RedisConnection` set, all API instances share the counters. If Redis does not
answer within a second, the instance counts alone for five seconds and then tries Redis again, so
during an outage a few requests take a second longer.

| Variable | Value |
| --- | --- |
| `IpRateLimiting__GeneralRules__<n>__Endpoint` | `*` or `verb:/path` (the verb can be `*`); no other wildcards |
| `IpRateLimiting__GeneralRules__<n>__Period` | Number and unit `s`, `m`, `h` or `d`, for example `15m` |
| `IpRateLimiting__GeneralRules__<n>__Limit` | Requests allowed per period, a whole number |
| `IpRateLimiting__EndpointWhitelist__<n>` | Endpoint without limits, written as above |
| `IpRateLimiting__IpWhitelist__<n>` | Client address or CIDR network without limits (IPv4 in IPv4 form) |

An unsupported value stops the start. The other keys of the former AspNetCoreRateLimit package
(`IpRateLimitPolicies`, `RealIpHeader`, `ClientWhitelist`, `HttpStatusCode` and so on) and its
`X-Rate-Limit-*` response headers no longer exist; such settings are ignored.

`Deployment__PublicBaseUrl` controls generated media URLs. It must be the
browser-reachable API origin, not a container-only service name. CORS origins
are exact origins: do not include paths, wildcards, credentials, or query
strings. A trailing slash is accepted and normalized.

Generate the VAPID pair once per environment with:

```bash
dotnet run \
  --project src/MessagingApp.Api/MessagingApp.Api.csproj \
  -- --generate-vapid-keys
```

Store the private output only in the deployment secret store. The endpoint
allowlist is an outbound-request security boundary; do not replace it with a
wildcard. Browser setup, key rotation, delivery fallback, and HTTPS
requirements are detailed in
[`WEB_PUSH_CONFIGURATION.md`](WEB_PUSH_CONFIGURATION.md).

New uploads are private storage objects referenced by a SQL `MediaAssets`
ownership record. Messages receive a stable
`/api/media/assets/{id}` URL instead of a provider URL, so moving between
S3-compatible services does not rewrite message history. The API proxies byte
ranges for audio/video seeking, forces documents to download, and authorizes
deletion from the ownership record. Existing `/media/...` links remain
available for backward compatibility.

The S3 principal needs bucket visibility plus object read/write/delete
permissions (`ListBucket`, `GetObject`, `PutObject`, and `DeleteObject`) for the
configured bucket. Keep the bucket private; browsers only access the stable API
delivery route.

With the S3 provider, new uploads do not write to `wwwroot`; the built-in video
placeholder is packaged with the application, so the application image can be
read-only. If a separate legacy-media volume is mounted and legacy deletion
must remain available, that volume still needs write permission.

Upload validation failures return `400`. Storage/database outages return `503`
with `retryable: true`, allowing clients to distinguish a bad attachment from a
temporary infrastructure failure.

All new avatar, image, video, audio, and document uploads are streamed through
ClamAV and format inspection before durable object storage. Detected content is
rejected with `400` and is never given a `MediaAssets` row or storage key.
Scanner errors, timeouts, and invalid daemon responses fail closed with a
retryable `503`. The readiness endpoint also probes clamd, so a Production
instance is removed from service when it cannot enforce this boundary.

New profile avatars use the same stable asset route and object storage as
message attachments. Replacing one deletes its previous durable asset only
after the user record points at the new asset. Older `/avatars/...` values
remain compatible and are cleaned up on a later successful replacement.

Clamd TCP provides neither authentication nor encryption. Place it on a
private service network or same-host boundary, restrict ingress to the API,
and never publish port 3310 publicly. Configure clamd's `StreamMaxLength` to at
least `104857600` bytes. Also set bounded expanded-content limits and
`AlertExceedsMax yes` so archive limits cannot silently turn into a scanning
bypass. Keep FreshClam signature updates persistent and monitor their age.

Asset reads are anonymous, matching the project's existing public attachment
behavior and allowing `<img>`, `<audio>`, and `<video>` elements to load without
putting bearer tokens in URLs. Asset IDs are random UUIDs. If private
conversation-scoped downloads are required later, add a short-lived signed
delivery policy before changing this contract.

For local S3-compatible testing, Compose includes a pinned MinIO service:

```bash
podman compose up -d minio

MediaStorage__Provider=S3 \
MediaStorage__ServiceUrl=http://localhost:9000 \
MediaStorage__Region=us-east-1 \
MediaStorage__BucketName=messaging-media \
MediaStorage__AccessKey=messaging-local \
MediaStorage__SecretKey=ChangeThisLocalMinioPassword \
MediaStorage__ForcePathStyle=true \
MediaStorage__AutoCreateBucket=true \
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj
```

Local development can also keep the default `FileSystem` provider, which writes
new objects under `App_Data/media`. That mode is deliberately rejected in
Production because its files are tied to one API instance.

For local malware-scanning tests, Compose includes the official ClamAV 1.4 LTS
feature image behind an opt-in profile. Its database is persisted in a named
volume and its TCP port is bound to loopback only:

```bash
podman compose --profile media-security up -d clamav

MalwareScanning__Enabled=true \
MalwareScanning__Host=localhost \
MalwareScanning__Port=3310 \
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj
```

The feature-version image tag intentionally follows ClamAV's latest supported
1.4 LTS patch and container revision. Revalidate it through staging before
moving to a new feature release. ClamAV recommends substantial memory for its
signature database; budget up to 4 GiB and watch real usage rather than
co-locating it blindly on a small API node.

## Frontend setting

Vite embeds `VITE_SERVER_URL` at build time. Set it to the same public API
origin used by `Deployment__PublicBaseUrl`:

```bash
docker build -f web/Dockerfile \
  --build-arg VITE_SERVER_URL=https://api.example.com \
  -t messaging-web web
```

## Templates and validation

- Use [.env.example](../../.env.example) as the environment-variable checklist.
- Use
  [`src/MessagingApp.Api/appsettings.Example.json`](../../src/MessagingApp.Api/appsettings.Example.json)
  when a JSON configuration file is preferred.
- Keep real secrets in the deployment platform's protected secret store.
- Terminate TLS before the API and ensure the application receives the original
  HTTPS scheme before enabling cross-site refresh cookies.

To verify the guard without contacting infrastructure, start the API in
Production with intentionally incomplete configuration. It should exit
immediately with a consolidated list of invalid keys:

```bash
ASPNETCORE_ENVIRONMENT=Production \
dotnet run --project src/MessagingApp.Api/MessagingApp.Api.csproj \
  --no-launch-profile
```

Do not deploy until a correctly supplied Production configuration passes this
guard and `/health/ready` reports healthy dependencies.
