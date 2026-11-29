# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

> **⛔ Not ready for a public launch.** The API has no authentication, so anyone who can reach the site can use the
> paid AI endpoints and edit the board. Authentication is **mandatory** before going public — see
> [docs/PUBLIC_LAUNCH.md](docs/PUBLIC_LAUNCH.md). Treat this as the top-priority prerequisite for any public release.

## Repository layout

```
s:\FlowBoard\
├── FlowBoardAPI\        ← .NET 8 solution (open in Visual Studio)
│   ├── FlowBoardAPI\   ← project folder (.csproj lives here)
│   └── FlowBoardAPI.Tests\ ← xUnit tests (SQLite in-memory, real MediatR handlers)
├── FlowBoardUI\         ← Vite + React + TypeScript frontend
├── FlowBoardMCP\        ← Node.js MCP server (TypeScript, Express)
├── .claude\commands\    ← Claude Code slash-command skill definitions
├── docs\
│   ├── REQUIREMENTS.md  ← Full product spec v1.5 (source of truth for all features)
│   ├── PUBLIC_LAUNCH.md ← must-do list before a public launch (authentication is a blocker)
│   └── ideas\
│       └── ai-features.md  ← AI feature ideation notes
├── docker-compose.yml   ← 4-service Docker Compose setup (db, api, frontend, mcp)
└── health_check_azure.ps1  ← post-deploy health check for Azure Container Apps
```

## Commands

### Backend (run from `FlowBoardAPI/FlowBoardAPI/`)
```bash
dotnet build                              # build
dotnet run                                # start API on http://localhost:5284
dotnet ef migrations add <Name>           # add EF Core migration
dotnet ef migrations remove               # remove last migration
dotnet test ../FlowBoardAPI.Tests         # run the API tests
```
If a running API locks `bin/Debug`, use `-c Release` for `dotnet test` / `dotnet ef`.
`db.Database.Migrate()` in `Program.cs` applies pending migrations automatically on startup — no need to run `dotnet ef database update` manually.

### Frontend (run from `FlowBoardUI/`)
```bash
npm run dev      # start dev server on http://localhost:5173
npm run build    # tsc + vite build
npm run lint     # eslint
npx tsc --noEmit # type-check only
```

### Docker (run from `s:\FlowBoard\`)
```bash
docker compose up --build   # build and start all services (db on 1433, api on 5284, frontend on 80, mcp on 3001)
docker compose down         # stop and remove containers
```

### Scripts (PowerShell, run from `s:\FlowBoard\`)

| Script | Purpose |
|---|---|
| `run_local.ps1` | Check prerequisites, restore packages, build API, then launch API and frontend each in a separate PowerShell window (LocalDB, no Docker). |
| `deploy_docker.ps1` | Stop existing Compose stack, rebuild all images, start all services in detached mode. |
| `deploy_azure.ps1` | Build API + frontend + MCP Docker images, push to ACR, deploy all three Container Apps, set secrets (Anthropic key, MCP API key), restart all containers. |
| `health_check_azure.ps1` | Verify the live Azure deployment: checks frontend HTTP 200, API `/api/boards/1`, SignalR negotiate, and replica status via Azure CLI. Requires `deploy-vars.ps1` and an active `az login`. |

`deploy_azure.ps1` requires two sibling files that are **not committed**:
- `deploy-vars.ps1` — defines `$ACR_NAME`, `$ACR_SERVER`, `$RG` (resource group); git-ignored, copy from `deploy-vars.example.ps1`.
- `deploy-secrets.ps1` (optional) — defines `$ANTHROPIC_API_KEY` and `$MCP_API_KEY`; if absent, keys are not updated on deploy.

## Architecture

### Backend — CQRS via MediatR, handlers work directly with DbContext

`Program.cs` wires everything: EF Core → SQL Server, MediatR (scans assembly for handlers), SignalR hub, CORS (origins from `AllowedCorsOrigins` in `appsettings.json`, fallback `http://localhost:5173`), `AnthropicClient` singleton (API key from `Anthropic:ApiKey`), the AI cost guards (rate limiting from `Infrastructure/RateLimiting.cs`, scoped `IAiBudget`), `ChatToolExecutor` + `ChatStreamHandler` scoped services, and `JsonStringEnumConverter` globally (so `Priority` serialises as `"Critical"` not `3`). No HTTPS redirect — dev runs on plain HTTP.

Data flow: **Controller → MediatR → Handler → AppDbContext (EF Core) → SQL Server**  
Real-time: **Handler → `IHubContext<BoardHub>` → SignalR → frontend**

There is no service layer — handlers inject `AppDbContext` directly and perform all database operations inline.

- `Models/` — EF entities: `Board`, `Column`, `TaskItem` (named `TaskItem` to avoid clash with `System.Threading.Tasks.Task`), `Priority` enum (Low=0 … Critical=3, values drive sort order)
- `Data/AppDbContext` — DbSets for boards, columns, tasks and `AiUsageDays` (daily token usage for the AI budget, keyed by UTC date); `TaskItem` explicitly mapped to table `Tasks`
- `Data/DbSeeder` — idempotent seed: one board "FlowBoard" + columns To Do / In Progress / Done; guarded by `AnyAsync`
- `DTOs/` — C# records; Priority is always a string in responses/requests
- `Controllers/` — thin; dispatch commands/queries via `IMediator`; `ColumnsController` catches `InvalidOperationException` returned from the handler and returns 409 when a column is not empty
- `Features/` — CQRS handlers, one folder per use-case (see below)
- `Behaviors/` — MediatR pipeline behaviors; currently `LoggingBehavior` logs all commands and queries
- `Hubs/BoardHub.cs` — SignalR hub; clients call `JoinBoard(boardId)` / `LeaveBoard(boardId)` to enter/leave the group `board-{boardId}`; the server broadcasts `BoardUpdated` to that group after any mutating operation

Task sort order is applied in `GetBoardQueryHandler`: `Priority DESC → CreatedAt DESC → Id ASC`. Clients must not re-sort — render tasks in the order the API returns them.

### Features (CQRS handlers)

```
Features/
├── Boards/
│   ├── GetBoard/           ← GetBoardQuery + Handler (queries AppDbContext directly)
│   ├── ReorderColumns/     ← ReorderColumnsCommand + Handler (int[] columnIds)
│   ├── SummarizeBoard/     ← SummarizeBoardQuery + Handler + BoardSummaryDto
│   ├── Chat/               ← ChatStreamHandler (tool loop, SSE), ChatToolExecutor, ChatTools (definitions),
│   │                         ChatContextBuilder (snapshot + system prompt), ChatRequest, ChatDto, ChatTurnState, ToolInput
│   ├── AiBudget.cs         ← daily token budget (SQL)
│   ├── AiLimits.cs         ← every AI cost cap in one place
│   └── StreamUsage.cs      ← token usage from a streamed Claude response
├── Columns/
│   ├── CreateColumn/       ← CreateColumnCommand + Handler
│   ├── UpdateColumn/       ← UpdateColumnCommand + Handler
│   └── DeleteColumn/       ← DeleteColumnCommand + Handler
└── Tasks/
    ├── CreateTask/         ← CreateTaskCommand + Handler
    ├── UpdateTask/         ← UpdateTaskCommand + Handler (PUT: replaces all fields; used by the UI)
    ├── PatchTask/          ← PatchTaskCommand + Handler (PATCH: omitted fields kept; used by MCP and chat update_task)
    ├── PriorityParser.cs   ← strict priority names (rejects numeric strings like "7")
    ├── MoveTask/           ← MoveTaskCommand + Handler (int targetColumnId)
    └── DeleteTask/         ← DeleteTaskCommand + Handler
```

#### AI cost guard

The API is public and unauthenticated (see [docs/PUBLIC_LAUNCH.md](docs/PUBLIC_LAUNCH.md)), so every path that calls Anthropic is capped. All limits live in `Features/Boards/AiLimits.cs`; anything that adds tokens per request (more context, history, tools) must stay capped there.

- **Daily token budget — the real ceiling.** `IAiBudget` (`AiBudget.cs`) stores usage per UTC day in the `AiUsageDays` table (survives restarts, shared by replicas). It is checked **before every Claude call** (controllers return 429 up front; the chat loop stops mid-turn with a `notice`) and usage is recorded after every call, including disconnected streams (`StreamUsage` reads the SDK's usage fields and estimates from characters if they are missing). Config `AiBudget:DailyInputTokens` / `DailyOutputTokens`, defaults 1,000,000 / 150,000 (≈ $0.18/day on Haiku 5.5; thinking tokens count as output).
- **Request rate limits** (`Infrastructure/RateLimiting.cs`, config `RateLimiting:*`, in memory): AI endpoints (`[EnableRateLimiting(RateLimitPolicies.Ai)]` on `/summary` and `/chat/stream`) are limited per client (10/min, 100/day) and globally (20/min, 300/day); board writes (`RateLimitPolicies.Writes` on tasks, columns, reorder) 120/min per client. The client key is `X-Real-IP`, which nginx sets from `X-Forwarded-For` via the realip module (`FlowBoardUI/nginx.conf*`); if the API is called directly, the socket IP is used. The API is pinned to one replica (`deploy_azure.ps1`) so in-memory counters are not multiplied.
- **Calls per request** — `AiLimits.MaxToolCallsPerTurn` = 5 tool executions per chat message, counting lookups, failed and unknown calls (`ChatTurnState.TryConsumeToolCall` runs before every call), so ≤ 6 Claude calls per message. There are no nested AI calls inside the chat. Truncated (`max_tokens`) replies are never retried automatically.
- **Tokens per call** — message ≤ 2000 chars; history ≤ 6 messages / 1500 chars per assistant message / 8000 chars total; request body ≤ 64 KB; compact board snapshot ≤ 6000 chars; `find_tasks` ≤ 10 results; `get_task` description ≤ 1500 chars; summary board text ≤ 20,000 chars. `BoardTextLimits` caps title 200 / description 2000 / column name 100 on create/update (DataAnnotations for HTTP; `BoardTextLimits.Validate` on the AI tool path).

UI mirrors: `CHAT_MAX_MESSAGE_LENGTH`, `CHAT_HISTORY_*`, `TASK_TITLE_MAX_LENGTH`, `TASK_DESCRIPTION_MAX_LENGTH` in `src/api/client.ts`; the MCP zod schemas use the same title/description limits. The streaming handler logs exceptions and sends only generic error text.

#### AI Board Summary (`GET /api/boards/{id}/summary`)

`SummarizeBoardQueryHandler` loads the full board with columns and tasks, builds a plain-text representation, and calls Claude Haiku 5.5 (`AiLimits.Model` = `claude-haiku-5-5`, adaptive thinking at effort `low`, `AiLimits.Effort`) via `Anthropic.SDK` to generate a daily-standup-style summary in English. Returns `BoardSummaryDto { string Summary }`. The `AnthropicClient` is registered as a singleton; the API key must be set in `Anthropic:ApiKey` — use [User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets) for local dev (`dotnet user-secrets set "Anthropic:ApiKey" "<key>"`).

#### AI Chat (`POST /api/boards/{id}/chat/stream`)

The only chat endpoint (the old non-streaming `POST /chat` was removed). Body: `ChatRequest { message, history? }` — `history` is the last few `{ role: "user" | "assistant", text }` messages, sent by the client, validated strictly (alternating roles starting with user and ending with assistant, size caps) and treated as untrusted context. `ChatStreamHandler` runs one Claude Haiku tool loop per message and streams Server-Sent Events:
  - **`token`** — `{ text }` — streamed assistant text (text from separate loop steps is separated by a blank line)
  - **`tool_call`** — `{ name }` — informational
  - **`done`** — `ChatDoneDto { message, proposedTasks?, proposedDeletions?, actions[], notice? }` — `message` is all text of the turn; `actions` lists every tool call the server ran or skipped (`{ tool, taskId?, ok, summary }`); `notice` is a server message the user must see (action limit reached, budget exhausted, reply cut off)
  - **`error`** — `{ message }` — generic error when nothing ran (if actions already ran, the stream ends with `done` + `notice` instead)

The system prompt (`ChatContextBuilder`) carries a **compact snapshot** (`#id | title | column | priority`, capped) and says honestly how many tasks were left out; board content and lookup results are marked untrusted. Tools (`ChatTools` definitions, `ChatToolExecutor` execution):
- **`create_task`** — creates a task immediately; returns the new task ID
- **`update_task`** — partial update via `PatchTaskCommand`; refuses to blank a title or an existing description (deletion must go through confirmation)
- **`move_task`** — moves a task immediately
- **`propose_task_deletion`** — proposal only (≤ 3 per message); the title on the confirmation card is read from the database, never taken from the model
- **`propose_subtasks`** — proposal only (≤ 10 per message)
- **`find_tasks`** — search titles/descriptions and/or a column, ≤ 10 results + total count
- **`get_task`** — one task in full

Every task/column ID is checked against the current board; priorities are parsed strictly (`PriorityParser`); tool inputs are read tolerantly (`ToolInput`, numbers as strings are accepted) so a type mismatch returns a tool error instead of aborting the turn.

### Frontend — single-page, no router

`App.tsx` renders `<BoardPage />` directly. No React Router, no global state library — `BoardPage` owns all state via `useState`.

Key patterns:
- **Optimistic updates then server reload**: drag-to-move and delete update local state immediately, then call the API and reload `getBoard(1)` to reconcile authoritative sort order
- **Undo delete (5-second grace period)**: deleting a task removes it from local state immediately but delays the actual API call by 5 seconds. During that window, the user can undo. The task is never sent to the server until the timer expires, so undo simply cancels the timer and reloads the board. State is tracked via `pendingDeletions: Map<number, PendingDeletion>`, `pendingIdsRef: Set<number>`, and `pendingTimersRef: Map<number, ReturnType<typeof setTimeout>>`. `UndoToastStack` renders stacked toasts with a CSS-animated countdown progress bar.
- **Real-time updates**: `BoardPage` connects to the SignalR hub on mount via `createBoardConnection()`, joins group `board-1`, and reloads board state when a `BoardUpdated` event arrives — reload is skipped while a drag is in progress to avoid race conditions
- **Drag & drop**: `DndContext` wraps the board; `useDraggable` on `TaskCard` (id = `task-{id}`, full task object in `data`); `useDroppable` on `KanbanColumn` (id = `column-{id}`). `DragOverlay` renders a rotated ghost card while dragging. Uses `@dnd-kit/core` and `@dnd-kit/sortable`
- `src/api/client.ts` — single Axios instance; `baseURL` is `VITE_API_URL` env var (falls back to `""` = same origin, works in Docker/prod); all API functions live here, including `reorderColumns()`, `getBoardSummary()` and `streamChatMessage(boardId, message, history, signal)` (async generator over SSE, yields `ChatStreamEvent` union: `token | tool_call | done | error`; uses the native `fetch` API rather than Axios; throws `RateLimitError` with the server's message on 429)
- `src/api/signalr.ts` — factory that creates a `HubConnection` to `/hubs/board` with `withAutomaticReconnect()`
- `src/types/index.ts` — shared TypeScript interfaces; `Priority` is a string union matching the backend enum names
- `src/components/` — `BoardPage`, `KanbanColumn`, `TaskCard`, `CreateTaskModal`, `EditTaskModal`, `UndoToastStack`, `SummarizeBoardModal`, `ChatPanel`, `AIToolsPanel`
- **TaskCard** displays `#id` (monospace gray) in the bottom-right corner of each card alongside the priority badge — allows users to reference tasks by number in the AI chat

**AIToolsPanel** is a fixed bottom-right floating widget (LinkedIn-style, `w-96`) rendered directly by `BoardPage`. It has two parts: a **toggle bar** at the bottom (always visible) with a "Summary" button that opens `SummarizeBoardModal`, and an **expandable ChatPanel** above it that slides open/closed. The panel height is user-resizable via a drag handle at the top edge (default 740 px, min 240 px).

**ChatPanel** is hosted inside `AIToolsPanel` and streams messages via `POST /api/boards/{id}/chat/stream` using `streamChatMessage()` (SSE async generator). It renders conversation history (blue user bubbles, gray AI bubbles) with token-by-token streaming — showing "Thinking…" until the first token arrives, then appending each `token` event's text in real time. In-flight streams can be cancelled via `AbortController` (`abortRef`). Assistant messages support inline `**bold**` markdown via `renderText()`. Each send includes `buildHistory(messages)`: the last completed user/assistant pairs (failed replies skipped), with the assistant text plus its successful action summaries, trimmed to the API's history limits. Displays:
- **Actions checklist** — ✓/✗ line per entry in `done.actions` (what the server really did)
- **Notice** — amber box with `done.notice`
- **Proposed tasks** — priority badges list + blue "Create tasks (N)" button; on confirm calls `createTask()` for each in parallel
- **Proposed deletions** — one card per proposal (`#id` + title from the DB) with its own red "Delete task" button; a 404 on confirm is shown as "no longer exists"
- **`onBoardChanged`** fires after a turn whose actions changed the board (create/update/move) unless a confirmation card is pending, and after the user confirms a proposal

The header has a **Clear** button that empties the conversation (and so the history sent with the next message). It is disabled while a reply is streaming or a proposal is being confirmed, and asks before discarding unconfirmed proposal cards. The conversation is in memory only — a page reload also clears it.

Includes **voice input** via the Web Speech API (`en-US`, continuous mode) — a mic button toggles recording; final transcripts are appended to the input field. Send shortcut is Shift+Enter.

### MCP Server — FlowBoardMCP (Node.js / TypeScript)

`FlowBoardMCP/` is a standalone TypeScript package that exposes 6 MCP tools over the network so AI agents (Claude Desktop, Cursor, etc.) can read and manage the board.

```
FlowBoardMCP/
├── src/
│   ├── index.ts          ← Express server: SSE (GET /mcp) + Streamable HTTP (POST /mcp)
│   ├── stdio.ts          ← Stdio entry point for Claude Desktop
│   ├── api/
│   │   └── client.ts     ← Axios wrapper around FlowBoard REST API
│   └── tools/
│       ├── board.ts      ← get_board, get_board_summary
│       └── tasks.ts      ← create_task, update_task (PATCH — omitted fields kept, no zod defaults), move_task, delete_task
├── Dockerfile
└── package.json          ← "type": "module", TypeScript ~5.7, NodeNext resolution
```

**Transports:**
- `index.ts` — HTTP server (port 3000 / 3001 locally). Supports two MCP transports simultaneously:
  - `GET /mcp` → SSE (`SSEServerTransport`) — stateful sessions tracked in memory by `sessionId`
  - `POST /mcp` → Streamable HTTP (`StreamableHTTPServerTransport`, stateless) or SSE message relay
- `stdio.ts` — spawned as a child process by Claude Desktop; communicates via stdin/stdout. **This is the only transport Claude Desktop (MSIX/Store) accepts via its config file.**

**Authentication:** `X-MCP-API-Key` header checked by `requireApiKey` middleware (constant-time compare). Fail-closed: the HTTP server exits on startup if `MCP_API_KEY` is unset, unless `MCP_ALLOW_UNAUTHENTICATED=true` (local dev only). The key is stored in `deploy-secrets.ps1` (`$MCP_API_KEY`) and injected as a Container App secret on deploy.

**Claude Desktop config** (MSIX install — path differs from non-Store installs):  
`C:\Users\<user>\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude\claude_desktop_config.json`
```json
{
  "mcpServers": {
    "flowboard": {
      "command": "node",
      "args": ["s:\\FlowBoard\\FlowBoardMCP\\dist\\stdio.js"],
      "env": { "FLOWBOARD_API_URL": "https://frontend.<env>.azurecontainerapps.io" }
    }
  }
}
```
The stdio server calls the FlowBoard REST API via the **frontend's public FQDN** because the API Container App uses internal-only ingress — nginx on the frontend proxies `/api/...` to the internal API.

**MCP commands (run from `FlowBoardMCP/`):**
```bash
npm install        # install dependencies
npm run build      # tsc → dist/
npm run dev        # tsx src/index.ts (HTTP server, dev mode)
node dist/stdio.js # run stdio transport directly (for testing)
```

### Database

**Local dev**: SQL Server LocalDB (`(localdb)\mssqllocaldb`), database `FlowBoardDb`.  
Files: `C:\Users\<user>\FlowBoardDb.mdf` / `FlowBoardDb_log.ldf`.  
Connect in SSMS or VS SQL Server Object Explorer with server name `(localdb)\mssqllocaldb`, Windows Authentication.

**Docker**: SQL Server 2022 container on port 1433. Connection string: `Server=db,1433;Database=FlowBoardDb;User Id=sa;Password=FlowBoard_Dev_123;TrustServerCertificate=True`.

## Key constraints from REQUIREMENTS.md

- No unique index on `Column.Order` — avoids constraint violations during reorder; ordering is enforced logically only
- `UseHttpsRedirection` is intentionally absent — plain HTTP for dev to avoid CORS/redirect issues with Axios
- `UseCors` must come before `UseAuthorization` and `MapControllers` in the pipeline; CORS policy allows the frontend origin with credentials (required for SignalR WebSocket upgrade)
- Board ID is hardcoded as `1` in the frontend — no auth, no multi-user, no multi-board yet. **Authentication is required before any public launch** ([docs/PUBLIC_LAUNCH.md](docs/PUBLIC_LAUNCH.md)).
- `VITE_API_URL` must be set in `.env` or Docker env for non-localhost deployments; empty string = same origin (correct for Docker Compose where nginx proxies the API)
- Anthropic API key is **never** committed — set via User Secrets locally (`Anthropic:ApiKey`) or as an env var / Docker secret in other environments
- `docs/REQUIREMENTS.md` v1.5 describes a much larger future scope (auth, teams, roles, comments, multiple boards) — do not implement features beyond the current phase without explicit instruction
