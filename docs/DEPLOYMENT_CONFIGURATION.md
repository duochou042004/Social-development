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
