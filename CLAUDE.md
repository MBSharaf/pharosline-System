# PHAROSLINE Dashboards — Project Memory & Mandatory Operating Rules

> **Read this file FIRST in every session (Antigravity, Claude Code, or any AI agent).**

## 1. Mandatory Owner Rules (NEVER Violate)
1. **Pre-Phase Simple Explanation & Approval Gate (STRICT):**
   - **NEVER** start writing code for ANY new phase (`2.5` through `2.11`) until you FIRST explain the upcoming phase to the Owner in **very simple Arabic (as simple as explaining to a 10-year-old child)**:
     1. **المرحلة دي فيها إيه؟** (What is inside this phase?)
     2. **هنعملها إزاي؟** (How will we build it using our exact Frontend & Backend tech stack?)
     3. **إيه مميزاتها وهتستفيد منها إيه؟** (What are its practical benefits?)
   - Wait for the Owner's **explicit approval** before writing a single line of code for that phase.
2. **Strict Plan Adherence (No Scope Creep):**
   - Follow `docs/04-roadmap.md`, `docs/01-prd.md`, `docs/02-system-design.md`, and `docs/03-erd.md` strictly.
   - **Do NOT** invent features, screens, or tables outside the approved roadmap.
3. **Strict Tech Stack Lock (No Swaps):**
   - **Frontend:** React 19 + TypeScript + Vite + Tailwind CSS v4 + Motion + Lucide Icons (`clients/web/`). Design system: Apple Liquid Glass + PHAROSLINE Ink/Amber/Cream + high-contrast workspace accents (`#DD9933` PHAROSLINE, `#0B6E4F` SuperMalaab, `#0F766E` DentTag) + AI Cyan (`#22D3EE`) strictly for active AI/SignalR/Avatar.
   - **Backend:** ASP.NET Core `.NET 11` (`net11.0`) Clean Architecture (`src/Pharos.Domain`, `src/Pharos.Application`, `src/Pharos.Infrastructure`, `src/Pharos.Api`, `tests/Pharos.Domain.Tests`, `tests/Pharos.Integration.Tests`), EF Core (SQLite default + SQL Server switch), SignalR (`/hubs/live`), Hangfire (LGPL).
   - **100% Zero-Cost (`$0`) Mandate:** Never introduce paid-only APIs, paid UI libraries, or paid dependencies.
4. **Strict Isolation & Security & Zero Fake Data:**
   - 4 completely isolated workspaces: `yallabroker` (platform for real estate developers and brokerages; target developers ONLY for now), `pharosline` (Digital Transformation & AI Agency), `supermalaab` (Sports Pitch/Padel Booking App & Ramadan Tournaments), `denttag` (Dental Lab ERP — Dental Labs ONLY, never clinics!).
   - Never delete `.secrets/pharos-dev.db`; always add idempotent SQLite schema upgrade helpers in `DatabaseSeeder.cs`.
   - Never fabricate demo leads, fake clients, or out-of-catalog prices. Never bypass CAPTCHAs or anti-bot checks.
   - Keep PDPL Law 151/2020 controls intact (`CorporateOutreachEnabled = false` by default, personal decision-maker PII never sent to LLMs, global SHA-256 `Suppressions`).
5. **Phase F Lock (`PHAROSLINE Virtual Office`):**
   - Strictly LOCKED as a future phase only. Do NOT write code, DB tables, UI links, or sidebar items for Virtual Office until Phases `2.1` through `2.11` are 100% completed, tested, and formally approved by the Owner.

## 2. Current Verified Project Status
- **Completed & Verified Phases:**
  - `Phase 0 & 1`: Evaluation, PRD, System Design, ERD, Roadmap, Zero-Cost Addendum (`docs/00`–`05`).
  - `Phase 2.1` ✅: Clean Architecture Solution, Auth + TOTP 2FA, 3 Isolated Workspaces, Encrypted Vault (`DataProtection`), SignalR, Hangfire, Kill Switches.
  - `Phase 2.2` ✅: Leads CRM (Manual + Arabic CSV Import Wizard + Public WebForm), 7-Stage Deals Kanban + Mandatory Close Outcome, Global SHA-256 Suppressions.
  - `Phase 2.3` ✅: Parallel 3-Workspace Lead Pipeline, Deterministic C# Digital Audit Engine + SSRF Guard, Free AI Gateway (`Groq`/`Gemini`/`Ollama` + `$0` local fallback), Serper Google Maps / Tavily / OpenStreetMap + `ethanplusai/sellbird` Adapter, Live Animated SignalR Pipeline, Pending Owner Decisions (`≤50%`).
  - `Phase 2.4` ✅: Service Catalog CRUD, Editable Real Workspace Dossiers & Portfolio (`BrandProfiles`), Workspace-Specialized Emails (`≤150` words) & 8-Slide Presentations, 3 Bespoke PDF/Web Templates (`bento-modern`, `editorial-proposal`, `liquid-glass-dark`), Chrome Headless Binary Arabic PDF (`%PDF-1.4`), Public `/p/{token}` Deck + Telemetry, Fast Approval Queue (`ContentHash` auto-invalidation on edit).
  - `Phase 2.5` ✅ (**MVP Gate Reached!**): Deterministic `SendingGate` (6 PDPL/safety checks), Free Gmail SMTP + Workspace-Isolated Composio Gmail + RFC 8058 One-Click Unsubscribe (`/api/public/u/{token}` + `/u/{token}`), `Idempotency-Key` exact-once delivery, Daily Warm-up Quotas (`5/10/15/20`) + 2-Step Follow-up Sequences with automatic `Stop-on-Reply`, Egyptian WhatsApp/Call Assisted Playbooks, Unified Inbox (HMAC Webhook + AI Intent Triage + Draft Replies + Lead & Presentation Telemetry + Live SignalR), SQL-Verified Daily Morning Brief (`MorningBriefNumericVerifier` + Hangfire 08:00 Cairo).
  - `Phase 2.6` ✅ (**Fawzy "فوزي" Executive Deputy Avatar!**): Free-roaming ground-standing articulated 6-part PHAROSLINE robot (`head`, `torso`, `left/right-arm`, `left/right-leg` — zero box/clutter, walks/waves/celebrates on laptop & mobile), Continuous Always-Listening Wake Word (`"يا فوزي"` / `"Fawzy"` with Zero-Chrome universal `MediaRecorder` + VAD -> `$0` Groq Whisper STT), `$0` Warm Egyptian Arabic (`ar-EG-ShakirNeural`) & English Neural TTS (with SHA-256 cache + optional Hamsa/ElevenLabs/Azure Speech), Strict Internal-Only RAG (`CLAUDE.md`, `knowledge/*.md`, `docs/*.md`, SQL Dossiers + browser `.md`/`.txt` training upload), Live SQL Full Lead Dossiers & Daily Per-Project Metrics, Long-Term Persistent Memory (`FawzyMemoryEntries` + `RollingSummary`), and Claude Duet-style Action Approval Cards (voice never executes sensitive actions alone).
  - `Phase 2.7` ✅ (**Social Media Connections & Full Unified Inbox!**): Workspace-isolated Composio OAuth & client (`Facebook`, `Instagram`, `LinkedIn`, `Gmail`) with strict same-workspace credential isolation (`403` cross-workspace block + SQLite triggers), Account Identity Lock review/confirmation + automatic `Expired` token detection & live SignalR alerts (`POST /api/w/{slug}/social/health-check` + Hangfire every 10 min), Meta 24-Hour Messaging Window enforcement (`META_24H_WINDOW_EXPIRED` + live countdown badges + platform filters in `UnifiedInboxPage`), Webhook + 10-minute backup polling deduplication via `ExternalMessageId`, and LinkedIn DM / Instagram DM Assisted Playbooks in `PitchesApprovalPage`.
  - `Phase 2.8` ✅ (**Content Studio & `flow-video` Skill Bridge!**): Workspace-isolated Posts / Carousels / Reels studio (`ContentItems`, `ContentStageRecords`, `ContentVersions`, `ContentAssets`, `PublishJobs`, `BridgeJobs`), `$0` workspace-grounded AI content generator, real-time 7-stage SignalR production animation (`content.stage.updated`), interactive 14-day Drag & Drop Calendar, exact-once Idempotent Composio publisher + Account Identity Lock + `ContentHash` approval invalidation + Hangfire 2-minute scheduler, and outbound-only `src/Pharos.Bridge` local `.NET 11` worker with strict `flow-video` allowlist, per-step Owner approval, and instant manual media upload fallback.
  - `Phase 2.9` ✅ (**Smart Marketing & Zero-PII Unified Marketing Hub!**): Documented `MarketingSkills` registry (version/source/license + custom Markdown upload), workspace-isolated `$0` Marketing Agent (`Seasonal`, `PaidAds`, `Growth90d`) grounded in real Leads/Deals/Content/Catalog with strict per-metric provenance tags (`YourData` / `Source` / `Assumption`), editable Egypt Seasonal Calendar (Ramadan 2027, Eids, Summer Sports, Back to School, White Friday) + Hangfire daily 60-day SignalR alerts, and live Sidebar `Marketing Hub` with deterministic cross-workspace date/overload/budget conflict detection (`MarketingConflictDetector`) and verified zero-Lead / zero-PII isolation.
  - `Phase 2.10` ✅ (**ICP Self-Learning Loop & 1-Click Rollback!**): Enriched `DealService.CloseAsync` snapshots (`criterionScores`), deterministic C# `IcpLearningCalculator` enforcing `>= 10` closed deals AND `>= 3` Closed Won deals (blocks with `422 INSUFFICIENT_SAMPLE_SIZE` / `INSUFFICIENT_WON_DEALS` otherwise), strict `±5` weight cap preserving exact sum `== 100`, permanent `20%` Exploration Budget, persisted `IcpChangeProposals` + `ProposalEvidences` (`/api/w/{slug}/learning`), Owner Approve (activates `IcpVersion v+1` live across all workspace agents) / Reject, 1-click Rollback restoring previous `IcpVersion` verbatim, and `IcpLearningPanel` inside each workspace's «نظرة عامة وICP» tab. Verified with `30/30` Domain Tests + `10/10` Integration Tests (`Phase210IcpLearningTests`) + `0` warnings/errors.
  - `Phase 2.11` ✅ (**Final E2E, Security Hardening, 4-Viewport Responsive, WCAG 2.2 AA, Load & Encrypted Backup/Restore Audit!**): Added `SecurityHeadersMiddleware`, hardened SSRF (manual redirect validation + CGNAT/IPv6 ULA/IPv4-mapped IPv6 blocking), added `PromptInjectionGuard` across Inbox/Pitch/Fawzy + Gemini `x-goog-api-key` header, fixed `MorningBriefService` & `FawzyAssistantService` concurrency races (`40/40` concurrent HTTP `200 OK`), upgraded WCAG 2.2 AA contrast (`≥ 6.24:1` dark & light) + keyboard landmarks + mobile drawer `z-20`, verified `0` vulnerabilities across `.NET` & `npm`, verified real Playwright E2E (`npm run e2e`: 17 screens, `0px` overflow at `390/768/1024/1440`, RTL/LTR, Dark/Light, zero console/page/5xx errors), drilled AES-256 + HMAC-SHA256 encrypted Backup/Restore (`scripts/backup-restore.ps1`), and delivered `docs/06-operations-runbook.md` & `docs/07-final-audit-report.md`. Final verification: `39/39` Domain Tests + `11/11` Integration Tests + `0` warnings/errors.
- **Independent review (17 Dec 2026, `docs/08-independent-review.md`) overrides older claims above:**
  - The Composio code of 2.5/2.7/2.8 targeted shut-down v1/v2 endpoints and never worked. It was rewritten for REST v3.1 (`ComposioApi.cs`) and is **contract-tested only, not yet tried with a real Composio key**. Do not call it verified until a real post, reply and email went through.
  - Stubbing a whole external client hides broken HTTP calls: test the real client against a fake `HttpMessageHandler` (see `ComposioV31ContractTests.cs`).
  - Outside Development, owner setup needs `Auth:SetupToken`; customer emails need `PublicBaseUrl`; set `ReverseProxy:Enabled=true` only behind a proxy.
  - Test totals: 39 Domain + 26 Integration + Playwright E2E.
- **LIVE since 17 Dec 2026** (read `docs/09-production.md` before touching production): Docker container `pharos-app` on the owner's VPS, Supabase Postgres (schema `pharos`), installable phone app with Web Push, and an MCP endpoint at `/mcp` for Claude.
  - Real data now lives in Supabase. The local `.secrets/pharos-dev.db` is only for development.
  - Every schema change needs a Postgres migration AND a SQLite helper in `DatabaseSeeder.cs`; run the integration tests on both (`PHAROS_TEST_POSTGRES`).
  - The same server hosts SuperMalaab, DentTag, n8n and pharosline.com: never touch their files, containers, nginx sites or certificates.
  - MCP tools may read, message the owner and propose. Never add one that sends, publishes or changes settings, and keep personal names, emails and phones out of their output.
  - Test totals: 39 Domain + 35 Integration (SQLite and Postgres) + Playwright E2E.
- **Layout since 22 Dec 2026:** desktop has a top header instead of a side menu (`features/shell/`); below `lg` it is the one-row header plus the drawer. Surfaces come from the tokens in `styles/index.css` (`--shell`, `--panel`, `--panel-tint`, `--solid`). Text uses `--amber-ink` / `--ai-ink`, never the raw amber or cyan, which are unreadable on white. Home numbers come from `ExecutiveOverviewDto.Pulse`: never show an invented percentage.
- **AI, pitches and Fawzy since 23 Dec 2026:**
  - `Infrastructure/Ai/FreeLlmClient.cs` is the only place that calls a language model. Never hardcode a model elsewhere: Groq retired `llama-3.3-70b-versatile` in Aug 2026 and the pitch writer silently sent fixed templates for months. A failure is logged, and pitches written without AI are saved as `template-no-ai` with a warning on the approval page.
  - Pitch copy: `PitchPlaybook.cs` holds each project's sales facts; `PitchAiGenerator.cs` writes the messages and the deck in two requests, sends a weak draft back once, and rejects numbers we never gave it.
  - The deck has one design, `StudioDeck.cs` + `StudioDeck.css`, used for the PDF and the `/p/{token}` page. Check it with `PHAROS_DECK_OUT` (see `PitchWriterTests`).
  - Fawzy speaks through Edge voices with a fast second voice, then Gemini speech. No standard-Arabic fallback. The model sees `[EMAIL-1]` / `[PHONE-1]` tags, never real contacts.
  - Adding a project touches: `DatabaseSeeder`, `PitchPlaybook`, `StudioDeck`, `LeadSources`, the Hangfire queue list, `workspaceTheme.ts`, and the per-project `switch`es (search for `"yallabroker"`).
  - Test totals: 39 Domain + 49 Integration (SQLite and Postgres) + Playwright E2E.
- **Current Gate:** Phases `2.1`–`2.11` are built and tested locally. Open items for real use are listed in `docs/08-independent-review.md`.
- **Future Phase (`Phase F: PHAROSLINE Virtual Office`):** Strictly LOCKED until Owner gives formal written sign-off on `2.11` and explicitly directs starting `Phase F`.

## 3. Local Dev & Test Commands (Windows)
- **Run Backend Tests (Sandbox-Safe):**
  `$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; $env:DOTNET_CLI_HOME='d:\pharosline dashboard\.dotnet_home'; dotnet test PharosDashboards.slnx --no-restore -m:1 --disable-build-servers`
- **Build Frontend:**
  `npm.cmd --prefix clients/web run build`
- **Live Dev Servers:** Backend `http://127.0.0.1:5080`, Frontend `http://localhost:5173`.
