# Contributor and agent guidance

## Project status

MultiScala is being built incrementally from a fresh workspace. The baseline scope is recorded in [documentos/MultiScala.md](./documentos/MultiScala.md); supplemental scheduling-engine requirements are in [documentos/AprimoramentoMotorEscalas.md](./documentos/AprimoramentoMotorEscalas.md). These are requirements sources, not evidence that a requirement has been implemented. Since December 2026 the core is being rebuilt (new engine `MultiScala.Engine`, independent validator `MultiScala.Validation`, new database `MultiScala.Data`, evaluation app `MultiScala.Planner`); the formal rules shared by engine and validator are in [docs/motor/REGRAS_FORMAIS.md](./docs/motor/REGRAS_FORMAIS.md). Version `1.0.0` (December 2026) is the first stable version of the new engine and the `MultiScala.Planner` app; the legacy Desktop/API code remains in the tree without integration. Do not describe planned capabilities as complete or tests as passing unless they have actually been run.

## Coordination model

The primary coordinating agent (Codex or Claude Code, whichever the project owner assigns) coordinates integration, owns cross-component decisions, reviews all work, and is responsible for final validation. Specialized contributors may work in bounded areas:

- Backend: API, persistence, authentication/authorization, and scheduling rules.
- Frontend: user-facing UI and public schedule consultation.
- Infrastructure: CI, packaging, and supporting documentation.

Agents share one workspace. Before editing, inspect the current tree and preserve unrelated work. Respect the assigned file ownership, communicate API contracts before relying on them, and do not revert another contributor's changes. The primary agent, not a subagent, makes the acceptance decision.

## Engineering constraints

- Target .NET 10 and Windows x64 for the end-user distribution target. Keep development/test paths usable without claiming distribution readiness.
- Prefer local SQLite; never store the production database in the executable directory by default, overwrite an existing database silently, or expose it through the public server.
- Enforce authorization in server-side logic. Public routes may return published schedule data only and must minimize personal information.
- Store password hashes, never plaintext passwords. Never commit credentials, tokens, real employee data, private signing keys, or a production database.
- Schedules work in whole days only (hours, breaks and minute totals belong to the time bank, not to the schedule) and must preserve the 5x2 requirement. The independent validator must never read engine code; make unsatisfied constraints explicit rather than publishing an invalid schedule.
- Do not make destructive firewall, database restore, repository visibility, remote, release, or update actions without explicit authorization and a safe, reviewable plan.
- Update `CHANGELOG.md` for meaningful changes. Keep docs aligned with behavior, and label unfinished or unverified areas.
- Do not claim build, test, Windows executable, update authenticity, or LAN behavior passed unless validated in a compatible environment.

## Integration checks

The API and UI must agree on a documented HTTP contract. Keep public and administrative surfaces separated by authorization and data projection. Before delivery, the primary agent should inspect the final diff and run the applicable build and tests; missing environment-dependent checks must remain listed as pending.

## Targeted testing policy

- Before testing, list changed files, behavior, direct dependencies, and material indirect risks. Choose tests that cover those changes rather than automatically running every harness after every edit.
- Prioritize focused unit/integration tests, impacted-component regression tests, essential compilation/package checks, and security/data-integrity checks related to the change.
- Reuse a previous passing result only when the relevant component and dependencies have not changed and no evidence indicates indirect impact.
- Run the full regression suite only for broad architectural changes, central components with widespread impact, concrete distributed regressions, security/data-integrity needs, or an explicit request.
- Bound potentially long-running commands, investigate abnormal duration, and use a smaller deterministic scenario where it still proves the behavior. Never treat a timeout or search limit as proof that no solution exists.
- Report which checks passed, failed, were skipped for lack of impact, or remain pending due to environment limitations. Never claim a check that was not executed.
- After targeted technical validation, prepare the updated Windows executable for practical evaluation. Do not publish a stable release automatically before the project owner’s evaluation unless explicitly authorized.

This policy is part of `documentos/AprimoramentoMotorEscalas.md` and applies to future project work.
