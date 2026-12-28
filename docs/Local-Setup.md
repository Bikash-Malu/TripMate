# Local Setup

## Prerequisites
.NET 10 SDK, Node 22+ (tested on 26), SQL Server (Express/LocalDB/Docker). No Azure needed.

## Backend
```bash
cd backend
dotnet restore && dotnet build
dotnet test
dotnet run --project src/TripMateAI.API
```
Required secret (the API will not start without it):
```bash
dotnet user-secrets set "Jwt:SigningKey" "<random 48+ char string>" --project src/TripMateAI.API
```

Connection string: `appsettings.Development.json` targets `localhost\SQLEXPRESS` with Windows auth (no credentials stored).
To use a different server or SQL login, override without committing secrets:
```bash
dotnet user-secrets init --project src/TripMateAI.API
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your connection string>" --project src/TripMateAI.API
```
Migrations are committed (see the list in [Database-Design.md](Database-Design.md)); create the database or bring it up to date with `database update`. Do this again after pulling changes that add a migration:
```bash
dotnet ef migrations add <Name> -p src/TripMateAI.Infrastructure -s src/TripMateAI.Infrastructure -o Persistence/Migrations
dotnet ef database update -p src/TripMateAI.Infrastructure -s src/TripMateAI.Infrastructure
```
Target another server for ef with the TRIPMATE_CONNECTION environment variable.

Swagger UI is available in Development at `/swagger`. Health check: `GET /api/health`.

## Frontend
```bash
cd frontend
npm install
cp .env.example .env
npm run dev
```
Checks: `npm run typecheck`, `npm run lint`, `npm test`, `npm run build`.

## External APIs
Keys go in user-secrets (backend). The frontend needs no keys. Never commit keys.

Uploaded documents are stored in `Storage:RootPath` (default `App_Data/uploads` next to the API). Keep that folder out of source control and back it up with the database.

AI planner and assistant. Without these they return a clear 503 and everything else works.
```
dotnet user-secrets set "Gemini:ApiKey" "<key from Google AI Studio>" --project src/TripMateAI.API
```
Environment variables work too (`Gemini__ApiKey`). Optional: `Gemini:Model` (default `gemini-3.5-flash-lite`).
Gemini is billed by Google, so generation is rate limited per user (`RateLimiting:AiPermitPerMinute`).


## Browser (end-to-end) tests
`cd frontend && npx playwright install chromium && npm run test:e2e`. This starts a test-only API (`backend/tests/TripMateAI.E2EHost`, SQLite and fakes, port 5087) and the Vite dev server (port 5173) itself; stop any API or dev server already on those ports first, or it will reuse them. See [Testing-Strategy.md](Testing-Strategy.md).

## Continuous integration
`.github/workflows/ci.yml` (GitHub Actions) builds and tests the backend (with coverage), type-checks, lints, tests and builds the frontend, checks NuGet and npm packages for known vulnerabilities, checks the docs (`node tools/check-docs.mjs`) and runs the browser tests. It needs no secrets. To run the same checks locally: `dotnet test` in `backend`; `npm run typecheck && npm run lint && npm test` and `npm run test:e2e` in `frontend`; `node tools/check-docs.mjs` at the root.

## Email
Password-reset and trip-invitation emails are sent over SMTP. Until it is configured, nothing is delivered (Development only logs the message).

Free option, Gmail: turn on 2-Step Verification for the account, create an **App Password** (Google Account → Security → App passwords), then:
```
dotnet user-secrets set "Email:Smtp:Host" "smtp.gmail.com" --project src/TripMateAI.API
dotnet user-secrets set "Email:Smtp:Username" "you@gmail.com" --project src/TripMateAI.API
dotnet user-secrets set "Email:Smtp:Password" "<16-character app password>" --project src/TripMateAI.API
```
Optional: `Email:Smtp:Port` (587), `Email:Smtp:EnableSsl` (true), `Email:Smtp:FromAddress`, `Email:Smtp:FromName`. Restart the API afterwards. Gmail limits free accounts to a few hundred messages a day, and messages can land in spam. Use a transactional provider for production. The password is never committed or logged.
