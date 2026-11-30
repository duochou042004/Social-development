# ADR-0002: Target .NET 10 LTS for the API, tests and images

- Status: Accepted (2026-11-30, approved by the repository owner at Gate G0 in session 3)

## Context

- .NET 8 (API target, images) left support on 2026-11-10; 8.0.34 is the final patch.
- .NET 10 LTS (10.0.15) and .NET 11 STS (11.0.0, released 2026-11-10) both end support on
  2028-11-14 per the Microsoft support policy.
- The test project already targets `net10.0`; the API rolls forward to .NET 10 in tests.
- EF Core 10 requires `net10.0`; EF Core 11 requires `net11.0`.
- CVE-2026-114147 (SignalR Redis backplane DoS) is fixed in 10.0.15.

## Decision

Move the API, test project, Dockerfiles and both CI systems to .NET 10 LTS with the latest
10.0.x patch, pinned via `global.json` (SDK feature band 10.0.1xx or later with
`rollForward: latestFeature`). Skip .NET 9 and .NET 11. Plan the next move to .NET 12 LTS
after its release and before 2028-11-14.

## Consequences

- One runtime across tests, CI and Production.
- Package majors move with the framework (EF Core, ASP.NET Core packages, Serilog.AspNetCore,
  Swashbuckle). Each is reviewed against the matrix in `docs/modernization/UPGRADE_MATRIX.md`.
- `RollForward=Major` is removed from the API so Production cannot silently run a different major.
- Rollback: the change is one PR plus image tags; revert the PR and redeploy the previous image.
  No schema change is allowed in the same release.
