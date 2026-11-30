# Runbook: Dependency Security Patching

## When

- A gate or `dotnet list package --vulnerable` / `npm audit --omit=dev` reports High/Critical.
- Monthly (Microsoft Patch Tuesday) for the .NET runtime and ASP.NET Core packages.

## Steps

1. Identify the advisory (GHSA/CVE), affected range and fixed versions from the GitHub Advisory
   Database or the vendor bulletin. Record the date read.
2. Decide reachability: is the vulnerable code path used by this application? Write the
   reasoning in the PR. Unreachable does not mean skip; it sets priority.
3. Choose the smallest fix: patch/minor in the same major first. A major bump becomes its own
   task with a compatibility review.
4. Branch `fix/deps-<package>-<yyyy-mm>` from `develop`; update only the affected packages;
   review the full lockfile diff (npm) and `dotnet list package --include-transitive` diff.
5. Run [LOCAL_VERIFICATION.md](LOCAL_VERIFICATION.md); CI E2E must pass.
6. If the fix cannot ship within the gate window, add an exception to
   `docs/modernization/RISK_DECISION_LOG.md` with owner and expiry (max 90 days).
7. After merge, rebuild images so base-image runtime patches are picked up; confirm the runtime
   version inside the image (`dotnet --list-runtimes` in the container).

## Rollback

Revert the PR and redeploy the previous image tag. Dependency patches must never be combined
with schema changes.
