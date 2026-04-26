# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Repository layout

```
s:\FlowBoard\
├── FlowBoardAPI\        ← .NET 8 solution (open in Visual Studio)
│   └── FlowBoardAPI\   ← project folder (.csproj lives here)
├── FlowBoardUI\         ← Vite + React + TypeScript frontend
└── REQUIREMENTS.md      ← Full product spec v1.5 (source of truth for all features)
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

## Architecture

### Backend — CQRS via MediatR over a service layer

`Program.cs` wires everything: EF Core → SQL Server LocalDB, MediatR (scans assembly for handlers), three scoped services, SignalR hub, CORS for the frontend origin (with credentials), and `JsonStringEnumConverter` globally (so `Priority` serialises as `"Critical"` not `3`). No HTTPS redirect — dev runs on plain HTTP.

Data flow: **Controller → MediatR → Handler → Service → AppDbContext (EF Core) → SQL Server LocalDB**  
Real-time: **Handler → `IHubContext<BoardHub>` → SignalR → frontend**

- `Models/` — EF entities: `Board`, `Column`, `TaskItem` (named `TaskItem` to avoid clash with `System.Threading.Tasks.Task`), `Priority` enum (Low=0 … Critical=3, values drive sort order)
- `Data/AppDbContext` — three DbSets; `TaskItem` explicitly mapped to table `Tasks`
- `Data/DbSeeder` — idempotent seed: one board "FlowBoard" + columns To Do / In Progress / Done; guarded by `AnyAsync`
- `Services/` — `BoardService`, `ColumnService`, `TaskService` each with a matching interface; consumed by MediatR handlers, not controllers directly
- `DTOs/` — C# records; Priority is always a string in responses/requests
- `Controllers/` — thin; dispatch commands/queries via `IMediator`; `ColumnsController` catches `InvalidOperationException` returned from the handler and returns 409 when a column is not empty
- `Features/` — CQRS handlers, one folder per use-case (see below)
- `Behaviors/` — MediatR pipeline behaviors; currently `LoggingBehavior` logs all commands and queries
- `Hubs/BoardHub.cs` — SignalR hub; clients call `JoinBoard(boardId)` / `LeaveBoard(boardId)` to enter/leave the group `board-{boardId}`; the server broadcasts `BoardUpdated` to that group after any mutating operation

Task sort order is applied in `BoardService.GetBoardAsync`: `Priority DESC → CreatedAt DESC → Id ASC`. Clients must not re-sort — render tasks in the order the API returns them.

### Features (CQRS handlers)

```
Features/
├── Boards/
│   ├── GetBoard/           ← GetBoardQuery + Handler (calls BoardService)
│   └── ReorderColumns/     ← ReorderColumnsCommand + Handler (int[] columnIds)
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

### Frontend — single-page, no router

`App.tsx` renders `<BoardPage />` directly. No React Router, no global state library — `BoardPage` owns all state via `useState`.

Key patterns:
- **Optimistic updates then server reload**: drag-to-move and delete update local state immediately, then call the API and reload `getBoard(1)` to reconcile authoritative sort order
- **Real-time updates**: `BoardPage` connects to the SignalR hub on mount via `createBoardConnection()`, joins group `board-1`, and reloads board state when a `BoardUpdated` event arrives — reload is skipped while a drag is in progress to avoid race conditions
- **Drag & drop**: `DndContext` wraps the board; `useDraggable` on `TaskCard` (id = `task-{id}`, full task object in `data`); `useDroppable` on `KanbanColumn` (id = `column-{id}`). `DragOverlay` renders a rotated ghost card while dragging. Uses `@dnd-kit/core` and `@dnd-kit/sortable`
- `src/api/client.ts` — single Axios instance with `baseURL: http://localhost:5284`; all API functions live here, including `reorderColumns()`
- `src/api/signalr.ts` — factory that creates a `HubConnection` to `/hubs/board` with `withAutomaticReconnect()`
- `src/types/index.ts` — shared TypeScript interfaces; `Priority` is a string union matching the backend enum names
- `src/components/` — `BoardPage`, `KanbanColumn`, `TaskCard`, `CreateTaskModal`, `EditTaskModal`

### Database
SQL Server LocalDB (`(localdb)\mssqllocaldb`), database `FlowBoardDb`.  
Files: `C:\Users\<user>\FlowBoardDb.mdf` / `FlowBoardDb_log.ldf`.  
Connect in SSMS or VS SQL Server Object Explorer with server name `(localdb)\mssqllocaldb`, Windows Authentication.

## Key constraints from REQUIREMENTS.md

- No unique index on `Column.Order` — avoids constraint violations during reorder; ordering is enforced logically only
- `UseHttpsRedirection` is intentionally absent — plain HTTP for dev to avoid CORS/redirect issues with Axios
- `UseCors` must come before `UseAuthorization` and `MapControllers` in the pipeline; CORS policy allows the frontend origin with credentials (required for SignalR WebSocket upgrade)
- Board ID is hardcoded as `1` in the frontend — no auth, no multi-user, no multi-board yet
- REQUIREMENTS.md v1.5 describes a much larger future scope (auth, teams, roles, comments, multiple boards) — do not implement features beyond the current phase without explicit instruction
