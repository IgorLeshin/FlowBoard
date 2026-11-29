# Public launch checklist

> ## ⛔ BLOCKER — do not make FlowBoard public without authentication
>
> **Authentication (or at least a captcha / invite gate) on the AI endpoints is mandatory before any public launch.
> This is the single most important item on this list.**
>
> Today the API has no auth and is reachable by anyone through the frontend's nginx proxy. Every visitor — or script —
> can call the Claude-backed endpoints (`POST /api/boards/{id}/chat/stream`, `GET /api/boards/{id}/summary`) and the
> unauthenticated write endpoints. The limits below only cap the damage; they do not stop abuse:
>
> - an attacker can use up the **shared daily AI quota in minutes**, so real users lose AI features for the rest of the day;
> - per-client limits are keyed by IP and can be spread across many IPs;
> - anyone can read, edit and delete every task.
>
> Authentication was deliberately left out of the current phase (see `docs/REQUIREMENTS.md` — auth is future scope).
> It must be built, and per-user limits added, before the app is shared outside a trusted group.

## What is already in place (cost guards)

| Guard | Where | Default |
|---|---|---|
| Daily token budget (SQL, survives restarts, shared by replicas) — checked before every Claude call | `Features/Boards/AiBudget.cs`, config `AiBudget` | 1,000,000 input + 150,000 output tokens/day (≈ $0.18/day on Claude Haiku 5.5, thinking tokens included in output) |
| AI request limits: global per minute / per day, per client per minute / per day | `Infrastructure/RateLimiting.cs`, config `RateLimiting` | 20/min, 300/day, 10/min/client, 100/day/client |
| Write limit per client (task/column create, update, move, delete, reorder) | same | 120/min/client |
| Max tool calls per chat message (≤ 6 Claude calls per message) | `AiLimits.MaxToolCallsPerTurn` | 5 |
| Capped prompt context, tool results, chat history, request body | `AiLimits`, `ChatRequest` | see `AiLimits.cs` |
| API pinned to one replica (in-memory counters would multiply otherwise) | `deploy_azure.ps1` | `--max-replicas 1` |

The worst case per day is the token budget, plus at most the calls already in flight when it runs out.

## Before launch — required

1. **Authentication** — see the blocker above. Then switch the per-client limits from IP to user ID.
2. **Anthropic Console spend limit** — create a dedicated workspace and API key for FlowBoard and set a **monthly spend
   limit and an alert** on that workspace. This is the hard backstop if everything in the app fails. When it is hit,
   AI requests fail; the app shows a generic "AI service is unavailable" message.
3. **Verify client IPs on Azure** — the per-client limits depend on nginx resolving the real client IP from
   `X-Forwarded-For` (`FlowBoardUI/nginx.conf.template`, `set_real_ip_from` + `real_ip_recursive off`).
   Check once after deploy: send AI requests from two different networks and confirm each gets its own
   10-requests-per-minute allowance. If every client shares one bucket, the proxy hop count or the trusted ranges
   are wrong. The limits then act as a stricter global limit, which is safe but unfriendly.
4. **API ingress** — keep the API Container App on internal-only ingress. A client that can reach the API directly can
   forge `X-Real-IP` and escape the per-client limits (the global limits and the token budget still apply).

## Before launch — recommended

- Review the budget numbers against expected traffic (`AiBudget:*`, `RateLimiting:*` in `appsettings.json`
  or Container App env vars such as `AiBudget__DailyInputTokens`).
- Add an alert on the `AiUsageDays` table (or the Anthropic usage dashboard) when daily usage passes ~80 %.
- Decide whether the MCP server's `get_board_summary` tool should stay enabled: it uses the same shared AI quota.
