# FlowBoard

A real-time Kanban board with a built-in AI assistant.

- **Board**: columns and tasks with priorities, drag and drop, and undo for deletions. Every open tab gets live updates through SignalR.
- **AI chat**: ask Claude in plain language to create, update, move or find tasks. Deletions and subtask lists are only proposed and need your confirmation.
- **AI summary**: a summary of the whole board in the style of a daily standup.
- **MCP server**: lets AI agents (Claude Desktop, Cursor, …) read and manage the board.

> ⚠️ **Not ready for a public deployment.** The API has no authentication. Anyone who can reach a deployed
> instance can edit the board and use the paid AI endpoints. Those endpoints are rate-limited and capped by a
> daily token budget, but nothing stops a stranger from using them. See [docs/PUBLIC_LAUNCH.md](docs/PUBLIC_LAUNCH.md).

## Stack

| Part | Tech |
|---|---|
| `FlowBoardAPI/` | .NET 8, ASP.NET Core, EF Core (SQL Server), MediatR (CQRS), SignalR, Anthropic.SDK |
| `FlowBoardUI/` | React 19, TypeScript, Vite, Tailwind CSS, dnd-kit |
| `FlowBoardMCP/` | Node.js 20, TypeScript, Express, Model Context Protocol SDK |

## Quick start

### Docker (all services at once)

```bash
MCP_API_KEY=<any-secret> docker compose up --build
```

| Service | URL |
|---|---|
| Frontend | http://localhost |
| API | http://localhost:5284 |
| MCP | http://localhost:3001/mcp (header `X-MCP-API-Key`) |
| SQL Server | localhost:1433 |

The MCP server refuses to start without `MCP_API_KEY`. For local experiments only, you can set
`MCP_ALLOW_UNAUTHENTICATED=true` instead. The AI features need an Anthropic API key: add `Anthropic__ApiKey`
to the `api` service environment in your own copy of the compose file. Never commit the key.

### Local development

Prerequisites: .NET 8 SDK, Node.js 20+, SQL Server LocalDB.

```bash
# API at http://localhost:5284 (database migrations run on startup)
cd FlowBoardAPI/FlowBoardAPI
dotnet user-secrets set "Anthropic:ApiKey" "<your-key>"
dotnet run

# Frontend at http://localhost:5173
cd FlowBoardUI
npm install
npm run dev
```

On Windows, `run_local.ps1` starts both, each in its own window.

### Tests

```bash
cd FlowBoardAPI/FlowBoardAPI.Tests
dotnet test
```

## Deployment to Azure

`deploy_azure.ps1` builds the images, pushes them to Azure Container Registry and deploys them to Azure Container Apps.
To set it up, copy `deploy-vars.example.ps1` to `deploy-vars.ps1` and fill in your values. Secrets go in
`deploy-secrets.ps1`. Both files are git-ignored.

## Documentation

- [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md): product specification
- [docs/PUBLIC_LAUNCH.md](docs/PUBLIC_LAUNCH.md): what must be done before a public launch
- [CLAUDE.md](CLAUDE.md): architecture and development notes

## License

[MIT](LICENSE)
