<div align="center">

# XsltCraft

**Low-code XSLT template designer for Turkish e-Invoice (e-Fatura) and e-Waybill (e-İrsaliye) — with AI assistance**

![Version](https://img.shields.io/badge/version-2.0.1-blue?style=flat)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=flat&logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-19.2-61DAFB?style=flat&logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-5.9-3178C6?style=flat&logo=typescript&logoColor=white)
![Vite](https://img.shields.io/badge/Vite-8-646CFF?style=flat&logo=vite&logoColor=white)
![Saxon HE](https://img.shields.io/badge/Saxon_HE-12.10-FF6F00?style=flat)
![Monaco Editor](https://img.shields.io/badge/Monaco_Editor-4.7-0078D4?style=flat&logo=visual-studio-code&logoColor=white)

![TailwindCSS](https://img.shields.io/badge/Tailwind-4-38B2AC?style=flat&logo=tailwindcss&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-green?style=flat)
![Status](https://img.shields.io/badge/status-active-brightgreen?style=flat)

</div>

---

XsltCraft is a web-based platform that lets you visually design XSLT print templates for **UBL-TR 2.1** XML documents (e-Fatura, e-Arşiv, e-İrsaliye) — no XSLT knowledge required. Drag blocks onto an A4 grid canvas, bind XPath values from your XML tree, validate against UBL-TR business rules, and download a production-ready `.xslt` file. Optional AI assistant (Ollama / Gemini) can refactor selections and chat in Turkish about your transformation.

---

## Features

### Visual editor
- **V2 grid canvas** — A4 page with free X/Y placement (mm), pixel-perfect resize handles, keyboard nudge (1 mm / 5 mm with `Shift`), undo/redo (`Ctrl+Z` / `Ctrl+Y`), block duplication (`Ctrl+D`), z-index overlay layer.
- **Block library** — Table, ForEach, Conditional (If / Choose), Image, Text, Heading, Paragraph, Divider, Spacer, DocumentInfo, LegalMonetaryTotal, Notes, BankInfo, QR / ETTN, GİB karekod & logo, Supplier / Customer party blocks. Auto-height by default; per-block margins (mm).
- **Live preview** — upload an XML file (or use the built-in default UBL invoice) and see rendered HTML update as you edit. Zoom 50–200 %.
- **XPath binding** — click any node in the XML tree explorer to bind it to a block field; resolved values shown inline.
- **XSLT generation** — block tree compiles to a valid, namespace-correct `version="2.0"` stylesheet (UBL-TR namespaces auto-included) whose bindings stay in an XPath 1.0 subset that renders identically on .NET and Saxon. Image assets are always embedded as base64 and no explanatory comments are emitted (the QR library loads from a CDN).

### Developer tools
- **XSLT editor (dev mode)** — raw XSLT in a Monaco editor, live preview (XSLT 1.0 → .NET, XSLT 2.0 → Saxon-HE 12.10 in an isolated worker process; 3.0 constructs are rejected), auto-format, folding, problems panel.
- **XPath Console** — interactive XPath 1.0 evaluator with namespace awareness; results show node type, name, value.
- **Profiler** — transform-time measurement, slow-region detection, performance hints.
- **Problems panel** — XML parsing errors + XSLT validation errors + UBL-TR business-rule violations in a tabbed view with line-number anchors.
- **Snippet library** — personal XSLT snippets with `Ctrl+Space` autocomplete; admin-curated public snippets shared with all users.
- **Keyboard shortcuts** — `ShortcutsDialog` lists every editor binding.

### UBL-TR validation
- **40+ business rules** — `UblTrBusinessRuleService` enforces UBL-TR 2.1 mandatory fields, monetary consistency, tax checks. Violations listed with line numbers.

### AI assistant *(optional, feature-flagged)*
- **Chat panel** — ask in plain Turkish ("KDV oranı kolonunu kaldır", "iskonto neden görünmüyor?"). The server finds the matching lines in the open template, the model writes only the lines that change, and the edited template is compiled before you see the suggestion.
- **Change card** — lists every changed line with its compile status; review the diff or apply with one click. Nothing is applied without your approval.
- **Refactor dialog** — select an XSLT range, ask for a transformation, preview the diff, apply on approval.
- **Two providers, one flow** — Gemini (`gemini-3.5-flash-lite`, `gemini-helium` for corrections) and/or a local Ollama model (`qwen3.5:9b`); if the first one cannot answer, the other takes over and the user is told. Per-user rate limit and daily token budget.
- **XML values stay private** — the model receives field paths with masked values, not the invoice data.
- **Admin AI page** — `/admin/ai` toggles the feature flag, picks the active provider, shows provider health and per-user daily usage.

### Templates & sharing
- **Personal drafts & templates** — save, version, preview (split-panel iframe) and edit; bulk multi-select / delete.
- **Free theme library** — admin-curated `.xslt` themes available to every user; one-click "use" flow.
- **Asset management** — upload logos / signatures (PNG, JPG, SVG); embedded as base64 in generated XSLT.

### Auth & admin
- **Authentication** — username + password (3–30 chars) or Google OAuth 2.0; JWT (15 min access, in-memory only) + HttpOnly refresh-token rotation (hashed at rest; sessions end after 2 h idle or 12 h absolute, reuse detection). Inactive users blocked at login / refresh.
- **Admin panel** — `/admin/users` (roles: Admin / Editor / User, activation, password reset, activity stats), `/admin/themes` (theme curation), `/admin/snippets` (public snippet library), `/admin/ai` (AI flags & usage).

---

## Tech stack

| Layer | Technologies |
|-------|--------------|
| Frontend | React 19, TypeScript 5.9, Vite 8, Zustand, TailwindCSS 4, @dnd-kit, React Router 7, Monaco Editor, lucide-react |
| Backend | .NET 10, ASP.NET Core Web API, Clean Architecture (Api / Application / Domain / Infrastructure), Saxon-HE 12.10 (IKVM, izole worker; XSLT 2.0 / XPath 2.0) + .NET `XslCompiledTransform` |
| AI | Gemini (`gemini-3.5-flash-lite`) and/or Ollama (`qwen3.5:9b`); server-side retrieval, edit placement and compile check; NDJSON streaming |
| Database | PostgreSQL 16, EF Core, Npgsql |
| Storage | `IStorageService` abstraction — `LocalStorageService` (dev), `S3StorageService` / **MinIO** (prod, S3-compatible) |
| Auth | JWT + refresh-token rotation, Google OAuth 2.0 |
| Tests | xUnit 2.9, Verify.Xunit (golden snapshots); XSLT-generator + AI assistant tests, plus non-blocking ECC eval cases (`Category=Eval`) |
| CI / CD | GitHub Actions (`ci.yml`, `release.yml`); production Docker stack (`docker-compose.prod.yml`, `nginx.conf`, `update.sh`) |

---

## Project structure

```
XsltCraft/
├── backend/
│   └── XsltCraft.slnx
│       ├── XsltCraft.Api               # ASP.NET Core Web API, controllers, rate limiting
│       ├── XsltCraft.Application       # Services, XSLT generator (V1 + V2), AI assistant
│       │   ├── Ai/                     # Source (index), Retrieval, Edits, Assistant (session), Chat, Vision
│       │   └── Prompts/                # Embedded markdown: Core/{Assistant,Refactor,Vision}
│       ├── XsltCraft.Application.Tests # xUnit + Verify golden snapshots
│       ├── XsltCraft.Domain            # Entities (User, Template, FeatureFlag, UserAiUsage…)
│       ├── XsltCraft.Infrastructure    # EF Core, storage, AI providers, XSLT worker pool + in-process grid host
│       ├── XsltCraft.Xslt.Saxon        # Saxon-HE 12.10 via IKVM (sandbox) — the only IKVM/Maven project
│       ├── XsltCraft.XsltWorker        # Isolated XSLT worker process (+ .Contracts: IPC frames)
│       └── *.Tests                     # Tests, Application/Infrastructure/Xslt.Saxon/XsltWorker test projects
├── frontend/
│   └── xsltcraft-ui/                   # Vite + React 19 app
│       └── src/
│           ├── store/                  # Zustand stores (auth, editor, xml, toast)
│           ├── services/               # API service layer (Axios + NDJSON streaming)
│           ├── components/             # Editor, AI panel, admin, layout
│           └── pages/                  # Route-level components (Dashboard, Editor, Admin, About…)
├── storage/                            # Local dev: themes/, assets/
├── .github/workflows/                  # ci.yml, release.yml
├── docker-compose.yml                  # Dev: Postgres + MinIO (+ minio-init)
├── docker-compose.prod.yml             # Prod: Postgres + MinIO + Nginx + API + UI
├── CHANGELOG.md
├── ROADMAP.md
└── XsltCraft_PRD_v2.md
```

---

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- *(Optional)* A Gemini API key and/or [Ollama](https://ollama.com) 0.40+ with `qwen3.5:9b` (~8 GB VRAM) for the AI assistant

### 1 — Start the database

```bash
docker compose up -d
```

PostgreSQL 16 on port `5432`; EF Core migrations applied automatically on first run.

### 2 — Start the backend

```bash
cd backend
dotnet run --project XsltCraft/XsltCraft.Api.csproj
```

API at `http://localhost:5000` (default `http` profile; the `https` profile serves `https://localhost:7066`).

### 3 — Start the frontend

```bash
cd frontend/xsltcraft-ui
npm install
npm run dev
```

App at `http://localhost:5173`.

### 4 — Seed admin user

On first run, the backend seeds an admin from `appsettings.Development.json`:

```json
"Admin": {
  "Email": "admin@example.com",
  "Username": "admin"
}
```

Set the password via user-secrets:

```bash
cd backend/XsltCraft.Api
dotnet user-secrets set "Admin:Password" "YourSecurePassword123"
```

### 5 — *(Optional)* Enable the AI assistant

At least one provider is needed. For Gemini, set `Ai:Gemini:Enabled` to `true` and `Ai:Gemini:ApiKey` in `appsettings.Development.json` or user-secrets. For a local model:

```bash
ollama pull qwen3.5:9b   # Ollama 0.40+, ~8 GB VRAM
ollama serve
```

Then switch the assistant on from `/admin/ai`. With the default `auto` preference Gemini answers first and the local model is the fallback; on a server without a GPU a local answer can take minutes.

### 6 — Run tests

```bash
cd backend
dotnet test                          # generator + AI assistant + golden snapshots
dotnet test --filter "Category=Eval" # ECC XSLT eval cases (regression harness)
```

---

## Environment variables

Key settings in `appsettings.Development.json`:

| Key | Description |
|-----|-------------|
| `ConnectionStrings:DefaultConnection` | PostgreSQL connection string |
| `Jwt:SecretKey` / `Jwt:Issuer` / `Jwt:Audience` | JWT signing config |
| `Google:ClientId` / `Google:ClientSecret` | Google OAuth (user-secrets) |
| `Storage:Provider` | `"Local"` (dev) or `"S3"` / `"MinIO"` (prod) |
| `Storage:LocalBasePath` | Base path for local file storage |
| `Ai:PreferredProvider` | `"auto"` / `"gemini"` (Gemini first) or `"ollama"` (local first); `/admin/ai` overrides it |
| `Ai:Gemini:Enabled` / `Ai:Gemini:ApiKey` | Turns the cloud provider on |
| `Ai:Gemini:Model` / `Ai:Gemini:StrongModel` | Everyday model and the one used for corrections (empty = off) |
| `Ai:Ollama:BaseUrl` / `Ai:Ollama:Model` / `Ai:Ollama:NumCtx` | Local model (default `NumCtx: 16384`; empty `Model` = off) |
| `Ai:*:ConnectTimeoutSeconds` / `Ai:*:FirstTokenTimeoutSeconds` | Per-provider timeouts |

---

## API overview

### Auth
| Method | Path | Description |
|--------|------|-------------|
| `POST` | `/api/auth/register` | Register (username + email + password) |
| `POST` | `/api/auth/login` | Login by **username**, returns JWT + refresh cookie |
| `POST` | `/api/auth/refresh` | Rotate refresh token |
| `POST` | `/api/auth/google` | Google OAuth login |

### Templates & preview
| Method | Path | Description |
|--------|------|-------------|
| `GET` | `/api/templates` | List free themes (public) |
| `GET` | `/api/templates/my` | List current user's templates |
| `POST` | `/api/templates` | Create new template |
| `PUT` | `/api/templates/:id` | Update block tree |
| `GET` | `/api/templates/:id/download` | Download generated `.xslt` |
| `POST` | `/api/preview` | Generate HTML preview from block tree + XML |
| `POST` | `/api/preview/raw` | Preview from raw XSLT + XML (dev mode) |
| `POST` | `/api/preview/user-template/:id` | Preview a saved V1 / V2 user template |
| `POST` | `/api/preview/validate-xslt` | Compile-check raw XSLT (1.0 / 2.0) |
| `POST` | `/api/preview/theme/:id` | Preview a published theme (anonymous allowed; 30/min per user or IP) |
| `POST` | `/api/assets/upload` | Upload image asset |

All preview / validation endpoints except theme preview require authentication. Errors use `{ error, line, column, kind, code, engine }` (400 content error, 429 busy / rate limit, 503 engine busy / unavailable with `Retry-After`).

### Validation & tooling
| Method | Path | Description |
|--------|------|-------------|
| `POST` | `/api/ubltr/validate` | UBL-TR 2.1 business-rule validation |
| `POST` | `/api/xpath/evaluate` | XPath 1.0 evaluator (namespace-aware) |
| `GET\|POST\|PUT\|DELETE` | `/api/user-snippets` | Personal snippet CRUD |

### AI *(feature-flagged)*
| Method | Path | Description |
|--------|------|-------------|
| `GET` | `/api/ai/status` | Is AI enabled (anonymous) |
| `POST` | `/api/ai/assistant` | Chat (NDJSON streaming, rate-limited) |
| `POST` | `/api/ai/refactor-selection` | Refactor a selected XSLT range |

### Admin *(role: Admin)*
| Method | Path | Description |
|--------|------|-------------|
| `*` | `/api/admin/themes` | Theme library |
| `*` | `/api/admin/snippets` | Public snippet library |
| `*` | `/api/admin/users` | User management (roles, activation, reset password) |
| `*` | `/api/admin/feature-flags/ai` | AI feature flag, provider, health, daily usage |

---

## 2.0.0 breaking changes

- Preview and `validate-xslt` endpoints now require authentication (old bundles get 401 — reload the page); new error body and status codes (see above).
- XSLT 2.0 is the ceiling: XPath 3.0 syntax and XSLT 3.0 constructs return `Unsupported`.
- `/api/render`, `DocumentController` and the frontend `Playground` were removed.
- Grid bindings outside the portable XPath subset render as a placeholder block with a `warnings` entry instead of failing the whole template.

Decisions: [ADR 007](./docs/ecc/decisions/007-xslt-engine-routing.md) (engine routing), [ADR 008](./docs/ecc/decisions/008-xslt-worker-isolation.md) (worker isolation).

---

## Documentation

- [CHANGELOG.md](./CHANGELOG.md) — full release history
- [ROADMAP.md](./ROADMAP.md) — upcoming work
- [SETUP_GUIDE.md](./SETUP_GUIDE.md) — detailed environment setup
- [CONTRIBUTING.md](./CONTRIBUTING.md) — contribution guide
- [VERSION_STRATEGY.md](./VERSION_STRATEGY.md) — semver policy
- [HANDOFF.md](./HANDOFF.md) — engineering handoff notes
- [XsltCraft_PRD_v2.md](./XsltCraft_PRD_v2.md) — product requirements

---

## License

MIT — see [LICENSE](./LICENSE) for details.

## Author

Developed by **Semih Polat**
