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
3. Take backups: SQL Server full backup, MongoDB dump/snapshot, object-store versioning enabled.
4. (future) Run the migration job once (`--migrate` mode) and verify it completed.
5. Deploy API replicas; wait for `/health/ready`; then deploy the web image.
6. Smoke test: OTP login, 1:1 send/receive across two browsers, group message, media upload,
   channel post, Web Push subscription status.
7. Merge `release/x.y.z` into `main`, tag `vX.Y.Z`, merge back into `develop`.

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
