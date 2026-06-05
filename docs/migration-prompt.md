# Migration Prompt: Azure → Vercel + Neon + Fly.io

Use this prompt to instruct Claude Code to perform the full infrastructure migration.

---

## Prompt

Migrate the FlowBoard project from Azure to a fully free stack: **Vercel** (frontend),
**Neon** (PostgreSQL database), and **Fly.io** (API + MCP server).

Read `docs/infra-migration-research.md` for full context on why and what needs to change.

### Prerequisites (done before running this prompt)

- [ ] Neon account created at neon.tech; project created; connection string available
- [ ] Fly.io account created at fly.io; `flyctl` CLI installed and authenticated (`flyctl auth login`)
- [ ] Vercel account created at vercel.com; GitHub repo connected to Vercel project
- [ ] GitHub repository exists and has the latest code pushed

### Tasks

#### 1. Database migration (SQL Server → PostgreSQL)

- In `FlowBoardAPI/FlowBoardAPI/FlowBoardAPI.csproj`:
  - Remove `Microsoft.EntityFrameworkCore.SqlServer`
  - Add `Npgsql.EntityFrameworkCore.PostgreSQL` (latest stable)
- In `FlowBoardAPI/FlowBoardAPI/Program.cs`:
  - Replace `UseSqlServer(...)` with `UseNpgsql(...)`
- In `FlowBoardAPI/FlowBoardAPI/appsettings.json`:
  - Update `ConnectionStrings:DefaultConnection` to PostgreSQL format:
    `Host=...;Database=FlowBoardDb;Username=...;Password=...;SSL Mode=Require`
- Inspect all EF Core entity models in `FlowBoardAPI/FlowBoardAPI/Models/` for
  SQL Server-specific type annotations and fix them
- Delete all existing migrations in `FlowBoardAPI/FlowBoardAPI/Migrations/`
- Recreate migrations: `dotnet ef migrations add InitialCreate`
- Update `docker-compose.yml`: replace the `db` service with `postgres:16` image
- Update local dev connection string in `appsettings.Development.json` or User Secrets
  to point to local PostgreSQL (`Host=localhost;Port=5432;...`)
- Build and run locally to verify migrations apply and seeder works

#### 2. API → Fly.io

- Create `FlowBoardAPI/FlowBoardAPI/fly.toml`:
  ```toml
  app = "flowboard-api"
  primary_region = "ams"

  [build]
    dockerfile = "Dockerfile"

  [http_service]
    internal_port = 5284
    force_https = true
    auto_stop_machines = true
    auto_start_machines = true
    min_machines_running = 0

  [[vm]]
    memory = "256mb"
    cpu_kind = "shared"
    cpus = 1

  [session_affinity]
    enabled = true
  ```
- Run `flyctl launch --no-deploy` from `FlowBoardAPI/FlowBoardAPI/` to register the app
- Set secrets:
  ```
  flyctl secrets set Anthropic__ApiKey=<key> --app flowboard-api
  flyctl secrets set ConnectionStrings__DefaultConnection=<neon-connection-string> --app flowboard-api
  ```
- Update `appsettings.json` `AllowedCorsOrigins` to include the Vercel frontend domain
- Deploy: `flyctl deploy` from `FlowBoardAPI/FlowBoardAPI/`
- Note the public API URL (e.g. `https://flowboard-api.fly.dev`)

#### 3. MCP Server → Fly.io

- Create `FlowBoardMCP/fly.toml`:
  ```toml
  app = "flowboard-mcp"
  primary_region = "ams"

  [build]
    dockerfile = "Dockerfile"

  [http_service]
    internal_port = 3000
    force_https = true
    auto_stop_machines = true
    auto_start_machines = true
    min_machines_running = 0

  [[vm]]
    memory = "256mb"
    cpu_kind = "shared"
    cpus = 1
  ```
- Run `flyctl launch --no-deploy` from `FlowBoardMCP/`
- Set secrets:
  ```
  flyctl secrets set MCP_API_KEY=<key> --app flowboard-mcp
  flyctl secrets set FLOWBOARD_API_URL=https://flowboard-api.fly.dev --app flowboard-mcp
  ```
- Deploy: `flyctl deploy` from `FlowBoardMCP/`

#### 4. Frontend → Vercel

- Create `FlowBoardUI/vercel.json`:
  ```json
  {
    "rewrites": [{ "source": "/(.*)", "destination": "/index.html" }]
  }
  ```
- In Vercel dashboard for the project:
  - Set environment variable `VITE_API_URL` = `https://flowboard-api.fly.dev`
  - Set root directory to `FlowBoardUI`
  - Set build command to `npm run build`
  - Set output directory to `dist`
- Trigger a deploy (push to GitHub or deploy manually via Vercel dashboard)

#### 5. Update CLAUDE.md

- Update the Architecture section to reflect the new stack
- Update Commands section with `flyctl deploy` instructions
- Remove Azure-specific sections or move to an archive note

#### 6. Smoke test

- Open the Vercel frontend URL in a browser
- Verify the board loads (tasks visible)
- Create a task, move a task, delete a task
- Verify AI summary works (calls Fly.io API which calls Anthropic)
- Verify SignalR real-time updates work (open two browser tabs)

### What to leave unchanged

- All business logic, CQRS handlers, SignalR hub
- Frontend components (no changes needed)
- MCP tool definitions
- `docker-compose.yml` for local Docker dev (update DB service only)
- `run_local.ps1` (LocalDB still works locally)
