# Architecture

## Backend (Clean Architecture, net10.0)
```
API  ──►  Application  ──►  Domain
 │            ▲
 └──►  Infrastructure ─┘   (implements Application interfaces)
```
- **Domain** – entities, enums, value objects (`Money`), exceptions. No dependencies.
- **Application** – interfaces (`IAppDbContext`, `ICurrentUser`, `IDateTimeProvider`), services, DTOs, FluentValidation validators, `ApiResponse<T>` / `PagedResult<T>`.
- **Infrastructure** – `AppDbContext` (EF Core 10 / SQL Server) and its migrations, and the adapters for everything outside the process: Gemini (`GeminiTransport`, planner and assistant), email, and file storage (`LocalFileStorage`).
- **API** – thin controllers, the request pipeline (`UseTripMatePipeline`: security headers, error handling, CORS, authentication, rate limiting, authorization), Serilog, Swagger (Development only).

### Cross-cutting conventions
- Every response uses the envelope `{ success, data, error: { code, message, details } }`.
- Exceptions map to status codes in one place: validation 400, unauthenticated 401, forbidden 403, not found 404, business rule 422, otherwise 500 with a generic message (no stack traces).
- `AuditableEntity`: `CreatedAt/UpdatedAt/CreatedBy/UpdatedBy` (UTC) and soft delete. `AppDbContext` stamps audit fields on save, turns hard deletes into soft deletes and applies a global `IsDeleted == false` query filter.
- All `decimal` properties default to `decimal(18,2)`. Money is never floating point.
- Roles are **trip-scoped** (`TripRole` on `TripMembers`), never global. Services turn "not a member" into 404 and "not a manager" into 403 (the shared helper is `TripAccess.LoadAsync`), and the security tests check every trip route.
- The server decides what a user may do (`canManage`, `canEdit`, `availableActions`); the UI only renders it.
- Derived values (payment status, balances, trip status) are computed, never stored, so they cannot go stale.
- **Notifications** are queued by `INotifier` inside the caller's unit of work: they are saved in the same transaction as the change that caused them, and never to the person who did it.
- External services sit behind interfaces (`IItineraryGenerator`, `ITripAssistant`, `IFileStorage`, `IEmailSender`) so tests replace them with fakes and nothing in the test suite touches the network.
- Rate limiting runs **after** authentication so per-user policies (`ai`, `invite`) see the caller.

## Tests and tooling
`backend/tests`: Domain, Application, Infrastructure and API integration projects, plus `TripMateAI.E2EHost` (a test-only API for the browser tests). `frontend/src/**/*.test.tsx` are component tests and `frontend/e2e` the Playwright tests. See [Testing-Strategy.md](Testing-Strategy.md). `.github/workflows/ci.yml` runs all of it; `tools/check-docs.mjs` checks that the docs match the code.

## Frontend
Feature-based folders (`src/features/*`), shared UI in `src/components`, app wiring in `src/app` (providers, router, layouts), a single Axios client in `src/services`, TanStack Query for server state, `@/` alias to `src/`.

## Package pinning note
Use the 10.x line of `Serilog.AspNetCore` and `Swashbuckle.AspNetCore`; 11.x targets a newer runtime and pulls in a `System.Text.Json` version flagged by the NuGet vulnerability audit (warnings are errors in this repo).

## Code style
The backend follows the same conventions as the AMS application, so both read the same way:
- **Plain constructors.** Every class takes its dependencies in an ordinary constructor and keeps them in `private readonly _field` members (the `AppDbContext` is always `_context`). No C# 12 primary constructors; long constructors list one parameter per line.
- **Thin controllers.** Every controller inherits `BaseController`, which supplies `CurrentUserId`. An action only calls one service method and wraps the result in `ApiResponse`; there is no logic in a controller.
- **Services do the work.** One service per feature (`TripService`, `MemberService`, ...) behind an `I...Service` interface, using the database context directly. Requests are validated with FluentValidation at the top of each method.
- **Plain DTOs** and a single response envelope (`ApiResponse<T>`) for every endpoint.
