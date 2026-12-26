# Runbook: Release and Rollback (Draft)

> Draft. The repository has no deployment target or manifests yet (roadmap Phase 4, M6).
> This runbook defines the procedure to implement; steps marked (future) do not exist today.

## Current reality

- Images are built from `src/MessagingApp.Api/Dockerfile` and `web/Dockerfile`; no registry
  publish or deploy job exists.
- The API applies EF migrations, creates Mongo indexes and seeds stickers at startup
  (`Program.cs`). Every replica does this on boot.
- Production configuration is validated at startup; see `docs/guides/DEPLOYMENT_CONFIGURATION.md`.
- Never set `ASPNETCORE_ENVIRONMENT=Development` outside a developer machine or CI: it enables
  Swagger and the OTP readout endpoint `GET /api/testing/last-otp`.

## Release procedure (target)

1. Merge `develop` -> `release/x.y.z` (existing convention in `.github/copilot-instructions.md`).
2. Build, scan and tag images with the commit SHA and version.
3. Check that `MediaStorage__Provider` is `S3` and the private bucket exists (K-17, D-46). Take backups: SQL Server full backup, MongoDB dump/snapshot, object-store versioning enabled.
4. (future) Run the migration job once (`--migrate` mode) and verify it completed.
5. Deploy API replicas; wait for `/health/ready`; then deploy the web image.
6. Smoke test: OTP login, 1:1 send/receive across two browsers, group message, media upload,
   channel post, Web Push subscription status.
7. Merge `release/x.y.z` into `main`, tag `vX.Y.Z`, merge back into `develop`.

## Duplicate client message IDs (T3.5, D-35)

Startup creates the unique index `senderId_tempId_unique`. If the API logs that it was not created,
some stored messages share a sender and `tempId`. Run this read-only query, before the release or
after the error, to list them:

```javascript
db.messages.aggregate([
  { $match: { tempId: { $type: "string" } } },
  { $group: { _id: { senderId: "$senderId", tempId: "$tempId" }, ids: { $push: "$_id" }, count: { $sum: 1 } } },
  { $match: { count: { $gt: 1 } } }
], { allowDiskUse: true })
```

Compare the contents first. A group with an empty or blank `tempId` holds different messages (other
clients could store one before T3.5): they need `tempId` set to null, not deletion. Both repairs change
data: the owner decides, after a backup. Then restart the API and check that the error is gone.

The first start with this index waits for it to be built, so with many stored messages the API takes
longer to become ready. While duplicates remain, every start of every API server repeats the build.

## Before the first .NET 10 deployment (D-59)

Not needed during development. Do these when a deployment is planned:

- Choose the media storage (D-46). Cloudflare R2 is preferred. Finish R2-UPLOAD-SETTINGS (backlog in `progress.json`)
  first and try an upload, a download with a range and a delete on a test bucket. Check whether R2 offers object
  versioning; if not, the backup in step 3 above needs another way.
- Run `scripts/count_legacy_member_rows.sql` once against the real database (next section).
- Behind a TLS proxy, set `Deployment__TrustedProxies` to the addresses of that proxy only
  (`docs/guides/DEPLOYMENT_CONFIGURATION.md`).

## Leftover member rows (F-34, F-35, D-57)

`scripts/count_legacy_member_rows.sql` is read-only and counts conversation rows left by banned, pending
or rejected members, and owners whose own member row is banned or pending. The API ignores such
conversation rows, so a count above zero does not block a release. Deleting rows changes data: the owner
decides, after a backup. An administrator of the group can approve a pending owner in the app. A user
counted in `RowsWithoutMember` can be added or join by invite again, unless the group is deleted; the row is then renewed
(REJOIN-AFTER-REJECT). A version without that fix refuses it, together with everyone else in the same request. Rolling
back to a version before D-57 makes the rows count again.

## Rollback

| Change type | Rollback |
| --- | --- |
| Code or dependency only | Redeploy previous image tags; verify `/health/ready` and smoke test |
| Framework upgrade (.NET 10) | Same as code-only; allowed because no schema change ships with it |
| Additive schema/index (expand) | Redeploy previous image; leave additive schema in place |
| Contract/destructive schema (contract) | Only after the previous version no longer needs the old shape; rollback = restore from backup taken in step 3 |
| Mongo featureCompatibilityVersion change | Restore from backup (binary downgrade not possible after FCV change) |

## Decision log

Record each release and rollback in `docs/modernization/RISK_DECISION_LOG.md` (decisions) and
`progress.json` (evidence).
