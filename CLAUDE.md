# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Repository layout

```
s:\FlowBoard\
├── FlowBoardAPI\        ← .NET 8 solution (open in Visual Studio)
│   └── FlowBoardAPI\   ← project folder (.csproj lives here)
├── FlowBoardUI\         ← Vite + React + TypeScript frontend
├── FlowBoardMCP\        ← Node.js MCP server (TypeScript, Express)
├── .claude\commands\    ← Claude Code slash-command skill definitions
├── docs\
│   ├── REQUIREMENTS.md  ← Full product spec v1.5 (source of truth for all features)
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
```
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

`Program.cs` wires everything: EF Core → SQL Server, MediatR (scans assembly for handlers), SignalR hub, CORS (origins from `AllowedCorsOrigins` in `appsettings.json`, fallback `http://localhost:5173`), `AnthropicClient` singleton (API key from `Anthropic:ApiKey`), `ChatStreamHandler` scoped service, and `JsonStringEnumConverter` globally (so `Priority` serialises as `"Critical"` not `3`). No HTTPS redirect — dev runs on plain HTTP.

Data flow: **Controller → MediatR → Handler → AppDbContext (EF Core) → SQL Server**  
Real-time: **Handler → `IHubContext<BoardHub>` → SignalR → frontend**

There is no service layer — handlers inject `AppDbContext` directly and perform all database operations inline.

- `Models/` — EF entities: `Board`, `Column`, `TaskItem` (named `TaskItem` to avoid clash with `System.Threading.Tasks.Task`), `Priority` enum (Low=0 … Critical=3, values drive sort order)
- `Data/AppDbContext` — three DbSets; `TaskItem` explicitly mapped to table `Tasks`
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
│   └── Chat/               ← ChatCommand + Handler + ChatStreamHandler + ChatDto (Claude tool use, SSE streaming)
├── Columns/
│   ├── CreateColumn/       ← CreateColumnCommand + Handler
│   ├── UpdateColumn/       ← UpdateColumnCommand + Handler
│   └── DeleteColumn/       ← DeleteColumnCommand + Handler
└── Tasks/
    ├── CreateTask/         ← CreateTaskCommand + Handler
    ├── UpdateTask/         ← UpdateTaskCommand + Handler
    ├── MoveTask/           ← MoveTaskCommand + Handler (int targetColumnId)
    └── DeleteTask/         ← DeleteTaskCommand + Handler
```

#### AI cost guard

Worst-case Anthropic spend is bounded by **requests/day × Claude calls per request × tokens per call**; each factor is capped:

- **Requests** — the three Anthropic-calling endpoints (`/summary`, `/chat`, `/chat/stream`) carry `[EnableRateLimiting(RateLimitPolicies.Ai)]`: a fixed-window burst limit (`RateLimiting:AiRequestsPerMinute`, default 20) plus a daily ceiling enforced by a `GlobalLimiter` that only applies to endpoints with that policy (`RateLimiting:AiRequestsPerDay`, default 300). Both are **global**, not per-IP (behind nginx + Azure envoy the client IP is not trustworthy), in-memory (reset on restart, per replica), and return 429. The Anthropic Console spend limit is the hard backstop.
- **Calls per request** — `AiLimits.MaxToolCallsPerTurn` = 5 tool executions per chat message (so ≤ 6 Claude calls, plus nested summary calls from `get_board_summary`).
- **Tokens per call** — `ChatRequest.Message` ≤ 2000 chars; `BoardTextLimits` (`Features/BoardTextLimits.cs`) caps task title 200 / description 2000 / column name 100 chars on create/update (DataAnnotations on the commands for HTTP; `BoardTextLimits.Validate` on the AI tool path, which bypasses MVC validation). Prompt builders also truncate pre-existing data: chat context shows ≤ 20 tasks with description excerpts of `AiLimits.ChatContextDescriptionMaxChars` and a column list capped at `ChatContextColumnsMaxChars`; the summary board text is capped at `AiLimits.SummaryContextMaxChars` (remaining tasks are counted, not listed).

UI mirrors: `CHAT_MAX_MESSAGE_LENGTH`, `TASK_TITLE_MAX_LENGTH`, `TASK_DESCRIPTION_MAX_LENGTH` in `src/api/client.ts`; the MCP zod schemas use the same title/description limits. The streaming handler logs exceptions and sends only a generic `error` SSE message.

#### AI Board Summary (`GET /api/boards/{id}/summary`)

`SummarizeBoardQueryHandler` loads the full board with columns and tasks, builds a plain-text representation, and calls Claude Haiku (`AnthropicModels.Claude45Haiku`) via `Anthropic.SDK` to generate a daily-standup-style summary in English. Returns `BoardSummaryDto { string Summary }`. The `AnthropicClient` is registered as a singleton; the API key must be set in `Anthropic:ApiKey` — use [User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets) for local dev (`dotnet user-secrets set "Anthropic:ApiKey" "<key>"`).

#### AI Chat (`POST /api/boards/{id}/chat` and `POST /api/boards/{id}/chat/stream`)

Two endpoints serve the same six-tool Claude Haiku loop:

- **`POST /api/boards/{id}/chat`** — handled by `ChatCommandHandler` (MediatR); waits for the full response, returns `ChatDto { string Message, List<ProposedTaskDto>? ProposedTasks, ProposedDeletionDto? ProposedDeletion }` as a single JSON body.

- **`POST /api/boards/{id}/chat/stream`** — handled directly by `ChatStreamHandler` (scoped service injected into `BoardsController`); streams the response as Server-Sent Events. SSE event types:
  - **`token`** — `{ text: string }` — one Claude output token; accumulated by the client into the assistant bubble
  - **`tool_call`** — `{ name: string }` — fired when a tool is being executed (informational)
  - **`done`** — `{ message, proposedTasks?, proposedDeletion? }` — signals end of response, carries any proposed actions
  - **`error`** — `{ message: string }` — signals a server-side error

Both handlers expose the same six tools to the model:
- **`create_task`** — immediately creates a task (title, description, priority, columnId)
- **`get_board_summary`** — returns the board in daily-standup format
- **`propose_subtasks`** — returns a list of subtasks for user confirmation (no side effects)
- **`update_task`** — immediately updates an existing task's title, description, and/or priority by taskId; loads current values and merges, so only provided fields change
- **`move_task`** — immediately moves a task to a different column by taskId + targetColumnId
- **`propose_task_deletion`** — returns a proposed deletion for user confirmation (no side effects)

`ProposedTaskDto` carries title, description, priority, and columnId; `ProposedDeletionDto` carries taskId and taskTitle — both require explicit user confirmation before the action is executed. The streaming handler loops until no more tool uses are returned, writing SSE events throughout.

### Frontend — single-page, no router

`App.tsx` renders `<BoardPage />` directly. No React Router, no global state library — `BoardPage` owns all state via `useState`.

Key patterns:
- **Optimistic updates then server reload**: drag-to-move and delete update local state immediately, then call the API and reload `getBoard(1)` to reconcile authoritative sort order
- **Undo delete (5-second grace period)**: deleting a task removes it from local state immediately but delays the actual API call by 5 seconds. During that window, the user can undo. The task is never sent to the server until the timer expires, so undo simply cancels the timer and reloads the board. State is tracked via `pendingDeletions: Map<number, PendingDeletion>`, `pendingIdsRef: Set<number>`, and `pendingTimersRef: Map<number, ReturnType<typeof setTimeout>>`. `UndoToastStack` renders stacked toasts with a CSS-animated countdown progress bar.
- **Real-time updates**: `BoardPage` connects to the SignalR hub on mount via `createBoardConnection()`, joins group `board-1`, and reloads board state when a `BoardUpdated` event arrives — reload is skipped while a drag is in progress to avoid race conditions
- **Drag & drop**: `DndContext` wraps the board; `useDraggable` on `TaskCard` (id = `task-{id}`, full task object in `data`); `useDroppable` on `KanbanColumn` (id = `column-{id}`). `DragOverlay` renders a rotated ghost card while dragging. Uses `@dnd-kit/core` and `@dnd-kit/sortable`
- `src/api/client.ts` — single Axios instance; `baseURL` is `VITE_API_URL` env var (falls back to `""` = same origin, works in Docker/prod); all API functions live here, including `reorderColumns()`, `getBoardSummary()`, `sendChatMessage()` (non-streaming), and `streamChatMessage()` (async generator over SSE, yields `ChatStreamEvent` union: `token | tool_call | done | error`); the streaming variant uses the native `fetch` API rather than Axios
- `src/api/signalr.ts` — factory that creates a `HubConnection` to `/hubs/board` with `withAutomaticReconnect()`
- `src/types/index.ts` — shared TypeScript interfaces; `Priority` is a string union matching the backend enum names
- `src/components/` — `BoardPage`, `KanbanColumn`, `TaskCard`, `CreateTaskModal`, `EditTaskModal`, `UndoToastStack`, `SummarizeBoardModal`, `ChatPanel`, `AIToolsPanel`
- **TaskCard** displays `#id` (monospace gray) in the bottom-right corner of each card alongside the priority badge — allows users to reference tasks by number in the AI chat

**AIToolsPanel** is a fixed bottom-right floating widget (LinkedIn-style, `w-96`) rendered directly by `BoardPage`. It has two parts: a **toggle bar** at the bottom (always visible) with a "Summary" button that opens `SummarizeBoardModal`, and an **expandable ChatPanel** above it that slides open/closed. The panel height is user-resizable via a drag handle at the top edge (default 740 px, min 240 px).

**ChatPanel** is hosted inside `AIToolsPanel` and streams messages via `POST /api/boards/{id}/chat/stream` using `streamChatMessage()` (SSE async generator). It renders conversation history (blue user bubbles, gray AI bubbles) with token-by-token streaming — showing "Thinking…" until the first token arrives, then appending each `token` event's text in real time. In-flight streams can be cancelled via `AbortController` (`abortRef`). Assistant messages support inline `**bold**` markdown via `renderText()`. Displays:
- **Proposed tasks** — priority badges list + blue "Create tasks (N)" button; on confirm calls `createTask()` for each in parallel
- **Proposed deletion** — task title + red "Delete task" button; on confirm calls `deleteTask(taskId)`
- **`onBoardChanged`** is suppressed while a confirmation card is pending (fired only after the user acts, or immediately after tools with no pending confirmation)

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
│       └── tasks.ts      ← create_task, update_task, move_task, delete_task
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
- Board ID is hardcoded as `1` in the frontend — no auth, no multi-user, no multi-board yet
- `VITE_API_URL` must be set in `.env` or Docker env for non-localhost deployments; empty string = same origin (correct for Docker Compose where nginx proxies the API)
- Anthropic API key is **never** committed — set via User Secrets locally (`Anthropic:ApiKey`) or as an env var / Docker secret in other environments
- `docs/REQUIREMENTS.md` v1.5 describes a much larger future scope (auth, teams, roles, comments, multiple boards) — do not implement features beyond the current phase without explicit instruction
