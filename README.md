# TripMate AI

AI-powered trip planner: itineraries (Gemini), trip collaboration, budgets,
contribution tracking and expense splitting.

| Part | Stack |
|---|---|
| `backend/` | ASP.NET Core Web API, .NET 10, EF Core 10, SQL Server, Serilog, Clean Architecture |
| `frontend/` | React, TypeScript, Vite, Tailwind CSS, TanStack Query |
| `docs/` | Architecture, setup, roadmap |

## Quick start
See [docs/Local-Setup.md](docs/Local-Setup.md).

```bash
# backend (http://localhost:5087)
cd backend && dotnet test && dotnet run --project src/TripMateAI.API
# frontend
cd frontend && npm install && npm run dev
```

## Documentation
| Read | For |
|---|---|
| [User-Guide](docs/User-Guide.md) | using the app |
| [Local-Setup](docs/Local-Setup.md) | running it, secrets, migrations, CI |
| [Architecture](docs/Architecture.md) | how the code is organised and the conventions it follows |
| [API-Documentation](docs/API-Documentation.md) | every endpoint |
| [Database-Design](docs/Database-Design.md) | tables, indexes, migrations |
| [Authentication](docs/Authentication.md), [Security](docs/Security.md) | sessions, tokens, protections, what the deployer must add |
| [AI-Integration](docs/AI-Integration.md) | Gemini, and what the AI is never trusted with |
| [Testing-Strategy](docs/Testing-Strategy.md) | the four test layers and how to run them |
| [Azure-Deployment](docs/Azure-Deployment.md) | running it on Azure: Bicep, pipeline, steps |
| [Development-Roadmap](docs/Development-Roadmap.md) | phases |

## Checks
```bash
cd backend && dotnet test                                   # ~440 tests
cd frontend && npm run typecheck && npm run lint && npm test
cd frontend && npx playwright install chromium && npm run test:e2e   # browser tests (start their own API and dev server)
node tools/check-docs.mjs                                   # docs match the code
```
The GitHub Actions workflow `.github/workflows/ci.yml` runs all of these on every pull request and push to `main`; it needs no secrets.

## Status
All twelve planned phases are complete: authentication, AI planner, trips, members and invitations, budget and payments, expenses and settlement, favorites and notifications, documents, AI assistant, analytics, tests and CI. See [docs/Development-Roadmap.md](docs/Development-Roadmap.md).
Not included, by decision: cloud/Azure deployment (all development and testing is local), and the items listed under *For the deployer* and *Known gaps* in [docs/Security.md](docs/Security.md).
