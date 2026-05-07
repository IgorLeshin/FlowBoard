Update CLAUDE.md to accurately reflect the current state of the codebase.

## What to check and update

1. **Repository layout** — verify the actual folder structure via Glob/ls; add new files/folders, remove ones that no longer exist.

2. **Architecture / Backend** — read `Program.cs` and compare with the description in CLAUDE.md:
   - Registered services, middleware pipeline
   - Models in `Models/`, DbSets in `AppDbContext`
   - New or removed controllers

3. **Features (CQRS handlers)** — check the `Features/` folder via Glob and update the handler tree.

4. **Frontend** — read key files (`App.tsx`, `src/components/`, `src/api/client.ts`, `src/types/index.ts`):
   - New or removed components
   - New API functions
   - Changes in patterns (state management, drag & drop, SignalR)

5. **Key constraints** — verify that fundamental constraints have not changed (CORS, Board ID, HTTPS, sort order).

## Update rules

- Update only what has actually changed — do not rewrite sections that are still accurate.
- Do not add descriptions of features that are not yet in the code.
- Do not remove sections without checking — first confirm the file/component has actually been removed.
- Preserve the style and format of the existing CLAUDE.md.
- After updating, briefly report what changed.
