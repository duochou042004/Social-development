# Web Push Configuration

The application uses the standards-based Push API with VAPID. Browser
subscriptions are stored in SQL Server, notifications are delivered through the
browser vendor's push service, and Brevo email remains the fallback when no
browser delivery succeeds.

## Generate VAPID keys

Generate one key pair per deployed environment:

```bash
dotnet run \
  --project src/MessagingApp.Api/MessagingApp.Api.csproj \
  -- --generate-vapid-keys
```

The command prints `WebPush__PublicKey` and `WebPush__PrivateKey`. Put the
private key in the deployment platform's protected secret store; never commit
either generated output to an environment file in this repository. Keep the
same pair while subscriptions are active. Authenticated browsers automatically
replace their subscription when the configured public key changes.

Configure:

```text
WebPush__Subject=mailto:operations@example.com
WebPush__PublicKey=<generated public key>
WebPush__PrivateKey=<generated private key>
WebPush__TimeToLiveSeconds=3600
WebPush__AllowedEndpointHosts=fcm.googleapis.com;updates.push.services.mozilla.com;web.push.apple.com
```

`Subject` must be a monitored `mailto:` address or a public HTTPS URL. The
endpoint allowlist limits authenticated users to known browser push services
and prevents the delivery worker from becoming an arbitrary outbound-request
facility. Add a provider host only after confirming it is the browser's real
Push API endpoint; leading wildcard subdomains such as
`*.push.example.com` are accepted.

Production refuses to start without a complete, valid key pair and subject.
Development may leave Web Push unconfigured; Settings then reports that state
and keeps the enable action disabled.

## Browser lifecycle

- Notification permission is requested only after the user chooses **Enable
  notifications** in Settings.
- The service worker owns closed-tab notification display and notification-click
  navigation. Clicking opens the exact conversation through a relative,
  same-origin URL.
- Existing approved subscriptions are synchronized after authentication
  without prompting again.
- Logout and the Settings disable action remove the server record and
  unsubscribe the browser. If the API cleanup fails, browser unsubscription
  still occurs and the server removes the now-expired endpoint after a `404` or
  `410` response.

Web Push requires a secure browser context. Production must serve the frontend
over HTTPS; browsers treat `localhost` as secure for local development.

## Delivery behavior

Message bursts are coalesced for five seconds per user/conversation. Connected
users receive SignalR events and are not sent a duplicate server push. Offline
users receive Web Push on every registered browser. Expired subscriptions are
deleted automatically. If no browser delivery succeeds, the existing Brevo
email notification is used as a fallback.

The migration intentionally drops legacy `DeviceTokens`: those rows contained
random `web_<UUID>` values that were never accepted by any push provider and
cannot be converted into Push API endpoint/key triples.
