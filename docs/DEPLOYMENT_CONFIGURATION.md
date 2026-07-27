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
| `MediaStorage__Provider` | `S3` (filesystem storage is rejected in Production) |
| `MediaStorage__ServiceUrl` | Optional HTTPS S3-compatible endpoint; omit for AWS S3 |
| `MediaStorage__Region` | S3 signing region |
| `MediaStorage__BucketName` | Pre-provisioned private media bucket |
| `MediaStorage__AccessKey` / `SecretKey` | Supply both, or omit both for the AWS credential chain |
| `MediaStorage__ForcePathStyle` | Usually `true` for S3-compatible providers; normally `false` for AWS S3 |
| `MediaStorage__AutoCreateBucket` | Must be `false` in Production |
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

Redis remains optional. Without `ConnectionStrings__RedisConnection`, the API
uses process-local SignalR and OTP storage and should therefore run as a single
instance only.

`Deployment__PublicBaseUrl` controls generated media URLs. It must be the
browser-reachable API origin, not a container-only service name. CORS origins
are exact origins: do not include paths, wildcards, credentials, or query
strings. A trailing slash is accepted and normalized.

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

## Frontend setting

Vite embeds `VITE_SERVER_URL` at build time. Set it to the same public API
origin used by `Deployment__PublicBaseUrl`:

```bash
docker build -f web/Dockerfile \
  --build-arg VITE_SERVER_URL=https://api.example.com \
  -t messaging-web web
```

## Templates and validation

- Use [.env.example](../.env.example) as the environment-variable checklist.
- Use
  [`src/MessagingApp.Api/appsettings.Example.json`](../src/MessagingApp.Api/appsettings.Example.json)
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
