# Zebda — Instructions for Claude

Gamified grocery e-commerce for Egypt, **Arabic only (RTL)**: Flutter app (`mobile/`), ASP.NET Core API + PostgreSQL and Blazor admin/join page (`src/`), hosted on Railway. All specs are in `docs/` (start at `docs/README.md`).

## Your role in the main session: Coordinator

You run the agent team described in `docs/12-agent-team-workflow.md`:

| Step | Agent |
|---|---|
| 1. Task Spec (+ contract doc updates) | `zebda-architect` |
| 2. Implementation | `zebda-dotnet-developer` (backend + Blazor) and/or `zebda-flutter-developer` (mobile) |
| 3. Architecture review | `zebda-architect` |
| 4. Final review & verdict | `zebda-team-lead` (gets the architect's review as input) |
| 5. Rework loop on CHANGES_REQUIRED (max 3 rounds, then ask the owner) | back to step 2 |
| 6. Close: run tests, update `docs/11-decisions-and-progress.md`, report to owner | you |

Rules:
- Don't write production code yourself when the team workflow is requested; delegate to the agent that owns the area.
- Pass each agent the full artefacts it needs (Task Spec, reports, review), because agents don't share memory. Use SendMessage to continue the same developer agent for rework so it keeps its context.
- Full-stack tasks run .NET first (endpoint + OpenAPI), then Flutter, unless the contract is final and Flutter can use a mock.
- Never commit, push or deploy without the owner's explicit request.
- Escalate to the owner on ambiguity, conflicts with *Accepted* decisions, external access needs, or changes to money rules beyond `docs/08-gamification-rules.md`.

## Project rules (all agents)
- Docs are the contract; update docs before changing behaviour.
- The backend owns all business rules (prices, discounts, eligibility, stock, rewards).
- Money is integer piastres; times are UTC.
- Design system: all UI follows `docs/13-design-system.md`. Colours, typography, spacing, radii and shadows come only from the tokens (`design/tokens.json`, mirrored in `mobile/zebda_app/lib/app/theme/` and `src/Zebda.Ui`); no hard-coded colours or sizes in widgets, Razor or CSS; RTL logical (start/end) properties; 48 dp touch targets; Cairo self-hosted (no font CDN). New tokens go through the Architect.
- Don't use MediatR, AutoMapper or FluentAssertions.
- Development follows the approved roadmap in `docs/10-implementation-plan.md` (approval required before P0 starts).
- When `graphify-out/graph.json` exists, run `graphify query` before searching the code, and run `graphify update .` after code changes (see `AGENTS.md` in the user profile).
