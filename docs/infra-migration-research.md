# Infrastructure Migration Research

## Current Azure Setup

The project is currently deployed to Azure using the following paid resources:

| Resource | Service | Estimated Cost |
|---|---|---|
| `flowboard-sql-ne` | Azure SQL Database (managed, not a container) | ~$5–15/month |
| `flowboardregistry` | Azure Container Registry (Basic tier) | ~$5/month |
| `flowboard-env` | Container Apps Environment | ~$0–5/month |
| `api`, `frontend`, `mcp` | 3 × Azure Container Apps | within env cost |

**Total: ~$10–25/month**, primarily driven by Azure SQL + ACR.
The project is running on a $200 Azure trial credit.

Key insight: the database on Azure is **Azure SQL Database** (a managed PaaS service),
not a SQL Server container. The SQL Server container in `docker-compose.yml` is only
used for local Docker development.

## Why Migrate

- Azure $200 credit will eventually run out
- No budget for a pet project
- AWS free tier is only 12 months — not a permanent solution
- Need a truly free, permanent hosting stack

## Target Stack

| Layer | Service | Cost | Notes |
|---|---|---|---|
| Frontend (React/Vite) | **Vercel** | Free forever | Auto-deploys on git push; ideal for static/SPA |
| Database | **Neon** | Free forever | Serverless PostgreSQL, 0.5 GB, auto-suspend |
| API (.NET 8) | **Fly.io** | Free tier | 3 shared VMs (256 MB RAM), container-based |
| MCP server (Node.js) | **Fly.io** | Free tier | Second VM on the same free allowance |

All three services support **Sign in with GitHub** — account creation takes ~30 seconds each.

## Required Code Changes

### 1. Database: SQL Server → PostgreSQL

- Replace NuGet package: `Microsoft.EntityFrameworkCore.SqlServer` → `Npgsql.EntityFrameworkCore.PostgreSQL`
- Update `Program.cs`: `UseSqlServer(...)` → `UseNpgsql(...)`
- Update connection string format to PostgreSQL syntax
- Recreate all EF Core migrations (SQL Server and PostgreSQL migrations are incompatible)
- Remove any `[Column(TypeName = "nvarchar(...)")]` annotations from models
- Update `docker-compose.yml` dev DB service: SQL Server 2022 image → `postgres:16`

### 2. Frontend: Azure Container App → Vercel

- Add `vercel.json` with SPA rewrite rule (`/*` → `/index.html`)
- Set `VITE_API_URL` environment variable in Vercel dashboard pointing to Fly.io API URL
- Connect GitHub repo to Vercel project for automatic deploys

### 3. API: Azure Container App → Fly.io

- Add `fly.toml` config file for the API app
- Set secrets via `flyctl`: `Anthropic__ApiKey`, connection string
- Update CORS `AllowedCorsOrigins` in `appsettings.json` to include Vercel domain

### 4. MCP Server: Azure Container App → Fly.io

- Add `fly.toml` config file for the MCP app
- Set `FLOWBOARD_API_URL` to the Fly.io API internal URL or public URL
- Set `MCP_API_KEY` secret via `flyctl`

### 5. Deploy Scripts

- Replace `deploy_azure.ps1` with Fly.io deploy script (`flyctl deploy`)
- Replace `health_check_azure.ps1` with Fly.io health check
- ACR (Azure Container Registry) no longer needed — Fly.io builds images internally

## Potential Issues

| Issue | Details |
|---|---|
| SignalR on Fly.io | SignalR WebSocket requires sticky sessions — configure `[session_affinity]` in `fly.toml` |
| Fly.io 256 MB RAM | .NET 8 API is typically 100–200 MB at idle; should fit, but monitor |
| Neon auto-suspend | DB suspends after 5 min of inactivity; first request after suspend has ~1s cold start |
| Fly.io free VM count | 3 VMs total free — API + MCP = 2, leaving 1 spare |
| No Docker Hub needed | Fly.io builds from source (Dockerfile) directly, no separate registry required |
