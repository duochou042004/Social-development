# Upgrade and Rollback Plan

> Status: Proposed (2026-11-30). Applies to roadmap Phases 1, 2 and the data-bearing parts of 3-4.

## 1. Principles

- Never bulk-upgrade. Group changes by risk: (1) patch/minor security updates, (2) framework
  major, (3) library majors one at a time, (4) data store versions.
- Separate code deploys from schema/index changes. A release that changes schema must be
  deployable and rollback-safe with the previous application version (expand/contract).
- Every upgrade PR states: versions before/after, advisories closed, breaking-change notes read,
  tests run, rollback steps.
- Keep the previous container image tags available until the next release is verified.

## 2. Dependency security update (T1.1)

1. Branch `fix/dependency-security-2026-12` from `develop`.
2. Update versions as listed in ROADMAP "First safe task"; `dotnet restore`, `npm install` within ranges.
3. Run [runbooks/LOCAL_VERIFICATION.md](../runbooks/LOCAL_VERIFICATION.md) fully.
4. Upload test: a TIFF renamed to `.png` must still be rejected or safely handled after T1.2.
5. Rollback: revert the merge commit; rebuild images; no data impact.

## 3. .NET 10 migration (T2.x)

Pre-work:
- Read the .NET 9 and .NET 10 breaking-change lists for ASP.NET Core, EF Core and the runtime
  (the project skips .NET 9). Record relevant items in the PR.
- Confirm all packages in `UPGRADE_MATRIX.md` resolve on `net10.0`.

Steps:
1. Add `global.json` (SDK 10.0.1xx, `rollForward: latestFeature`).
2. API `TargetFramework` -> `net10.0`; remove `RollForward`.
3. Microsoft packages -> latest 10.0.x; EF Core 10; Serilog.AspNetCore 10.x; Swashbuckle (10.x
   or 11.x) or built-in OpenAPI; keep the dev-only Swagger exposure.
4. Model check: `dotnet ef migrations add Net10Noop` must produce an empty `Up`/`Down`. If not,
   stop and investigate; delete the generated files before committing.
5. Dockerfiles: `sdk:10.0`, `aspnet:10.0`, `USER $APP_UID`; ensure filesystem media mode is
   not used in Production (S3 required) so no writable volume is needed.
6. CI: GitHub and GitLab install only SDK 10; E2E uses the same SDK.
7. Run all gates and the Compose smoke test.

Rollback:
- Application: redeploy the previous image tag (.NET 8.0.34). Valid because this release has no
  schema change and the cookie/JWT format is unchanged.
- Data: none required. If any EF model drift was found and a migration was produced, the
  migration ships in a separate later release, never with the framework change.

## 4. Schema and index changes (Phases 3-4)

- Move `MigrateAsync`, `CreateIndexesAsync` and sticker seeding out of `Program.cs` startup into a
  release job (a `--migrate` command mode of the same image, run once per release).
- Expand/contract: add nullable columns/fields and new indexes first; deploy code that writes
  both; backfill; then remove old fields in a later release.
- Unique Mongo index for idempotency (ADR-0003): run a duplicate-detection aggregation first;
  build the index with the release job; rollback = drop index (application tolerates absence).
- Refresh-token hashing (T3.7, D-43, D-44): the migration `HashRefreshTokens` converts the stored
  tokens to their digest in place and adds `FamilyId` and `RotatedAt`; nobody is signed out. Stop the
  previous version before the migration runs: a token it stores afterwards stays raw until it expires.
  The migration rewrites every row in one statement with the default command timeout; if the table
  is large, delete the expired rows first (`DELETE FROM RefreshTokens WHERE ExpiresAt < GETUTCDATE()`).
  Rollback: the previous version runs on the new schema, but it compares the cookie with the stored
  value, so a leaked digest would be a valid token there. In this order: stop the new version, revoke
  all rows (`UPDATE RefreshTokens SET IsRevoked = 1`; the `Down` migration does the same), start the
  previous version. Users sign in again.

## 5. Data store upgrades

| Store | Plan | Rollback |
| --- | --- | --- |
| MongoDB 7.0 -> 8.0 | Staging first with production-like snapshot; set `featureCompatibilityVersion` only after verification period | Before FCV change: binary downgrade to 7.0. After FCV change: restore from backup |
| SQL Server 2022 | No change needed before 2028 | n/a |
| Redis | Decide version/vendor after lifecycle and license check; data is ephemeral (OTP, backplane) | Redeploy previous version; OTPs reissued |

## 6. Backups (prerequisite for any data-bearing change)

SQL Server full backup, `mongodump` (or snapshot) and object-store versioning taken before the
release job runs; restore drill performed in staging at least once before Phase 3 schema work.
Details in [runbooks/RELEASE_AND_ROLLBACK.md](../runbooks/RELEASE_AND_ROLLBACK.md).
