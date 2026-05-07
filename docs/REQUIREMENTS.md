# FlowBoard — Technical Specification

> Version: 1.5  
> Date: 2026-04-26

---

## 1. System Goal

A web application for task management in a Kanban board format with real-time collaboration support.

---

## 2. Users and Roles

### Global Roles

| Role | Description |
|---|---|
| **Admin** | Absolute full control: creating/deactivating users, teams, boards, tasks, and managing roles |
| **User** | A registered user with no global privileges; rights within a team are determined by the team role |

> Self-registration is not available — only the Admin creates users.

> Admin is a **global** role and **does not belong to any team**. The Admin role is **immutable** — it cannot be changed to another team role. Admin **cannot be deactivated**.

### Team Roles (per-team)

| Role | Description |
|---|---|
| **Team Admin** | Full control over all boards and tasks in their team: creating/deleting boards, managing tasks, managing team membership. A team can have multiple Team Admins |
| **Board Admin** | Full control only over boards they own. A team can have multiple Board Admins |
| **Member** | Basic team member — can work with tasks on boards they have been assigned access to |

> A single user can belong to multiple teams with different roles (e.g., Team Admin in one team and Member in another).

> Team roles (Member, Board Admin, Team Admin) can be changed. Assigning and removing the **Team Admin** role is only available to **Admin** — a Team Admin cannot change another Team Admin's role.
> The **Board Admin role is assigned explicitly** by Admin or Team Admin when adding a user to a team. A Board Admin can exist in a team without any boards — in that case they see an empty board list and can create a new board, automatically becoming its owner.
> A Team Admin can simultaneously be the owner (Board Admin) of specific boards.

### User Deactivation

- Deleting users is **not implemented** — Admin can only **deactivate** a user.
- A deactivated user cannot log in; their active tokens are revoked.
- Tasks of a deactivated user **are not deleted**. Administrators (Admin, Team Admin, Board Admin) must decide independently: reassign the assignee or delete the tasks.
- Deactivated users **remain in the assignee field** of tasks but are displayed in the UI with a **"deactivated"** label (strikethrough name or a special icon).
- Users removed from a team also remain in the assignee field of tasks but are displayed with a separate **"no longer a team member"** label. These two labels are visually distinct.

### Board Ownership (Board Admin)

- A Board Admin **owns** the boards they created.
- A **Team Admin** who creates a board automatically becomes its **Board Admin** (owner) and can reassign the board to another Board Admin.
- An **Admin** who creates a board **does not become a Board Admin** (Admin does not belong to any team); the board remains without a Board Admin until one is explicitly assigned.
- Admin or Team Admin can **assign** an existing board to a specific Board Admin.
- If a board has no Board Admin, it is managed only by Team Admins and Admin.
- If a Board Admin is removed from a team, their boards become **ownerless** (orphaned); Team Admin or Admin can assign a new Board Admin.
- If a Board Admin is reassigned away from a board (loses ownership but remains in the team), they continue to see that board **as a regular Member** if they have access to it; if there is no access — the board is not visible to them.

### Member Access to Boards

- A Member can only see boards they have been explicitly assigned to by Admin, Team Admin, or Board Admin.

### Guest
The guest role is **not implemented** in this version.

---

## 3. Teams

- Admin creates teams and users.
- A team groups users with team roles.
- Deleting a team **cascades and deletes** all associated boards, columns, and tasks.
- A single user can belong to multiple teams.
- A board **belongs to one team**.
- When a user is removed from a team, their access to all boards in that team is automatically revoked. Tasks where they are the assignee **are not cleared** — in the UI the assignee is shown with a **"no longer a team member"** label (separate from the deactivation label).

---

## 4. Boards

- The **team** is the owner of a board.
- One team can have many boards.
- Standalone boards (without a team) are **not implemented** in this version.

### Board Operations

| Operation | Admin | Team Admin | Board Admin | Member |
|---|---|---|---|---|
| Create board | ✅ | ✅ (becomes Board Admin in their team) | ✅ (becomes owner) | ❌ |
| Delete board | ✅ | ✅ (in their team) | ✅ (own boards) | ❌ |
| Assign Board Admin to board | ✅ | ✅ (in their team) | ❌ | ❌ |
| Assign Member to board | ✅ | ✅ (in their team) | ✅ (own boards) | ❌ |
| Remove Member from board | ✅ | ✅ (in their team) | ✅ (own boards) | ❌ |
| View board list | ✅ (all) | ✅ (all in their team) | ✅ (own boards only) | ✅ (assigned only) |

---

## 5. Columns

- When a board is created, default columns are automatically created: **To Do / In Progress / Done**.
- Columns can be added, deleted, renamed, and reordered.
- When **creating** a new column, the API accepts a desired position (1-based); all subsequent columns shift to the right. If no position is specified — the column is added at the end.
- Column order is stored via the `Order` field (integer, starting at 1).
- When reordering columns, all `Order` values are renumbered.
- **Deleting a column with tasks is blocked** — all tasks must be moved or deleted before the column can be removed.

### Column Operations

| Operation | Admin | Team Admin | Board Admin | Member |
|---|---|---|---|---|
| Create / delete / rename / move column | ✅ | ✅ (in their team) | ✅ (own boards) | ❌ |

---

## 6. Tasks

### Task Fields
- Title
- Description
- Priority: `Low` / `Medium` / `High` / `Critical`
- Status (determined by the column)
- Assignees (multiple, only from users with access to the board)
- Created / updated timestamps

### Behavior
- Tasks within a column are sorted **by priority** (Critical → High → Medium → Low); equal priority → **by creation date** (newer first); equal date → **by `Id`** (lower Id first). Manual task reordering is **not supported**.
- Moving tasks via drag & drop — **within a single board only** (between columns). Updates in real time for all users via SignalR.
- After moving a task to another column, its position in the new column is determined by **sorting** (priority + creation date) — the drop position during drag & drop is ignored.
- An assignee can only be selected from users who have **access to the board** (i.e., assigned to the board, not just team members).

### Assignee Rules

- Any board participant (including Member) can assign or remove **any** user with access to the board as a task assignee.

### Task Operations

| Operation | Admin | Team Admin | Board Admin | Member |
|---|---|---|---|---|
| Create task | ✅ | ✅ | ✅ (own boards) | ✅ |
| Edit task (all fields) | ✅ | ✅ | ✅ (own boards) | ✅ |
| Move task | ✅ | ✅ | ✅ (own boards) | ✅ |
| Delete task | ✅ | ✅ | ✅ (own boards) | ❌ |
| Assign / remove assignee | ✅ | ✅ | ✅ | ✅ |

---

## 7. Comments

- Any board participant can add comments to tasks.
- A user can edit and delete **their own** comments.
- Admin, Team Admin, Board Admin can delete **others'** comments on their boards.
- New comments appear for all users in real time via SignalR.
- Comments by deactivated users **are not deleted**; the author is displayed with the same label as in the task assignee field.

---

## 8. Real-time (SignalR)

SignalR uses two subscription groups:
- **Board group** — users who have opened a specific board.
- **Team group** — users who are on the team's board list page.

The following events are broadcast to all users **who currently have the board open in their browser** (connected to the SignalR board group):

| Event |
|---|
| Task created |
| Task changed (title, description, priority, assignee) |
| Task moved between columns |
| Task deleted |
| Comment added |
| Comment changed |
| Comment deleted |
| Column created / renamed / deleted / moved |
| Board deleted |

### Board List Updates (team group)

The following events are broadcast to users **on the team's board list page** (connected to the SignalR team group):

| Event |
|---|
| Board created |
| Board deleted |

### Behavior When a Board is Deleted

If a board is deleted while users are viewing it, they are shown a **notification** of the deletion and redirected to the board list.

### User Deactivation and SignalR

When a user is deactivated, the server **forcibly closes** all their active SignalR connections immediately (without waiting for the access token to expire).

### Other

- Conflict strategy during simultaneous edits: **last-write-wins** (no warning to the user).
- Online status of participants is not displayed in this version.
- Each browser tab creates a **separate SignalR connection**; this is standard library behavior — no special handling required.

---

## 9. Authentication

- Users are created only by **Admin** (self-registration is not available). When creating a user, the following are specified: **name**, **login**, and **password**. There is no password policy in this version.
- The system has **exactly one Admin**. Admin cannot be created manually via the UI — their account is managed only via seed.
- The first Admin is created automatically on first launch via **seed from configuration** (login and password are set in `appsettings`). The seed checks for the presence of **any** Admin in the system — if an Admin already exists, the seed is **skipped silently** (regardless of the login in the config).
- Login uses **JWT**: a short-lived **access token** (20 min) + a long-lived **refresh token** (10 days).
- When the access token expires, the client automatically refreshes it via the refresh token. On each refresh, a **new refresh token is issued** (rotation), and the old one is revoked.
- When the refresh token expires, the user must re-authenticate (log in again).
- Refresh tokens are stored in the database. When a user is deactivated, all their refresh tokens are **deleted from the DB**; active SignalR connections are closed immediately; issued access tokens expire after their TTL (20 min).
- Password change by the user is **not implemented** in this version.
- Email verification and OAuth are **not implemented** in this version.

---

## 10. Architecture

### Approach
- **Modular monolith** — single deployment, logical separation into modules.
- **CQRS + MediatR**: Commands → state changes; Queries → data reads.
- All operations go through the MediatR pipeline (validation, logging, authorization via behaviors).

### Modules

| Module | Responsibility |
|---|---|
| **Identity** | Login, JWT + refresh tokens, user management (Admin), deactivation |
| **Teams** | Team CRUD, member management and roles |
| **Boards** | Board CRUD, assigning Board Admins and Members to boards |
| **Columns** | Column CRUD, ordering |
| **Tasks** | Task CRUD, assigning assignees, priorities |
| **Comments** | Comment CRUD for tasks |
| **Realtime** | SignalR hubs, event broadcasting |

---

## 11. Database

- **SQL Server** via **EF Core** (Code First, migrations).
- Cascade delete: Team → Boards → Columns → Tasks → Comments.

---

## 12. Backend Stack

| Component | Technology |
|---|---|
| Framework | ASP.NET Core Web API (.NET 8) |
| ORM | EF Core (Code First) |
| Realtime | SignalR |
| CQRS | MediatR |
| Validation | FluentValidation (MediatR pipeline behavior) |
| Logging | Serilog (file sink, 14-day rotation) |
| API documentation | Swagger |
| Authorization | JWT Bearer + Refresh Tokens |

---

## 13. Frontend Stack

| Component | Technology |
|---|---|
| Framework | React + TypeScript |
| Bundler | Vite |
| Routing | React Router |
| Styling | Tailwind CSS |
| Server state | React Query (TanStack Query) |
| Client state | Zustand |
| Drag & drop | @dnd-kit |
| Realtime | SignalR client (@microsoft/signalr) |
| HTTP | Axios |

---

## 14. Non-Functional Requirements

- **Logging**: Serilog, file sink. Logs older than 14 days are automatically deleted (rolling file policy).
- **Error handling**: global middleware for catching exceptions, unified `ProblemDetails` response format.
- **Scalability**: within the monolith — horizontal scaling is not required at this stage.
- **Deployment**: locally (dev), Docker + Azure in the future.
- **Pagination**: not implemented in this version — data is loaded in full.
- **Tests**: not implemented in this version.
- **API versioning**: not required in this version.

---

## 15. Out of Scope (This Version)

- Self-registration
- Password change by the user
- User deletion (deactivation only)
- Standalone boards (without a team)
- Guest access
- OAuth / social login
- Email verification
- Due dates on tasks
- Labels / tags on tasks
- Task change history
- Online status of participants
- Notifications (email, push)
- Task search and filtering
- Manual task reordering within a column
- Moving tasks between boards
- List pagination
- Tests
- Docker / CI/CD (to be implemented later)
