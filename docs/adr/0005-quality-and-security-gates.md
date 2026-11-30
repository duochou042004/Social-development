# ADR-0005: CI quality and dependency-security gates

- Status: Accepted (2026-11-30, approved by the repository owner at Gate G0 in session 3)

## Context

CI runs build, tests, lint, type-check, build and E2E, but not formatting, dependency audit,
secret scanning, SAST, container scanning, SBOM or coverage. Advisories accumulated silently
between 2026-08-15 and 2026-11-30 (F-01, F-02, F-12). Toolchains are unpinned (F-18).

## Decision

Introduce gates in two steps so existing work is not blocked by pre-existing debt:

1. **Report mode** (non-blocking, artifacts only): `dotnet format --verify-no-changes`,
   `dotnet list package --vulnerable --include-transitive`, `npm audit --omit=dev`, secret scan,
   coverage (Coverlet, later Vitest).
2. **Blocking mode** once the baseline is clean: fail on any High/Critical advisory in the
   production dependency tree without a documented, expiring exception in
   `docs/modernization/RISK_DECISION_LOG.md`; fail on format drift; coverage must not decrease.

Toolchains are pinned (`global.json`, `.nvmrc`/`engines`), identical in GitHub and GitLab.
Automated update PRs (Dependabot or Renovate) are grouped by ecosystem and must pass all gates.

## Consequences

- Each exception has an owner and an expiry date.
- The tool choice (Dependabot vs Renovate, scanner vendor) is left to the implementing task;
  both CI systems must run equivalent checks.
