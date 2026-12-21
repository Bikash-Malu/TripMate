# Testing Strategy

Four layers, each catching what the one below cannot. Everything runs locally with no network, no real Gemini or Google keys and no SQL Server.

| Layer | Where | What it proves | Run |
|---|---|---|---|
| Unit (backend) | `backend/tests/TripMateAI.Domain.Tests`, `Application.Tests`, `Infrastructure.Tests` | Business rules (money, splits, lifecycle, memberships), validators, file rules, and the Gemini / storage adapters driven through a scripted HTTP handler | `dotnet test` |
| Integration (API) | `backend/tests/TripMateAI.API.IntegrationTests` | The real pipeline, controllers, services and EF Core against in-memory SQLite, with fakes for Gemini, email, file storage and the assistant | `dotnet test` |
| Component (frontend) | `frontend/src/**/*.test.tsx` (vitest, testing-library, msw) | Each page against a mocked API: forms, validation, loading / empty / error states, accessibility roles | `npm test` |
| End to end | `frontend/e2e` (Playwright) | The real browser, real Vite app and real API pipeline together | `npm run test:e2e` |

## Numbers (at the end of phase 11)
Backend: about 440 tests. Line coverage across the backend assemblies is about 98% (measured with `dotnet test --collect:"XPlat Code Coverage"`; the lowest files are the development-only email logger and the SQL Server branch of dependency injection). Frontend: about 190 component tests and 20 browser tests.

## End-to-end setup
`backend/tests/TripMateAI.E2EHost` is the production API pipeline (`UseTripMatePipeline`, shared with `Program.cs`) with three substitutions: a throwaway SQLite database in the temp folder, fake Gemini / Google / email / storage / assistant, and one extra route, `GET /__e2e/emails?to=`, so a test can read the invitation email a real inbox would have received. It listens on `http://localhost:5087` (the frontend's default API address). **It is for testing only and must never be deployed.**

`npm run test:e2e` starts the host and the Vite dev server itself (Playwright `webServer`), and reuses them if already running. The first run needs a Chromium: `npx playwright install chromium`. Each test registers its own users with unique emails, so tests do not depend on each other or on order. Rate limits are raised in the host so a long run is not throttled.

What the browser tests cover: sign up / sign in / sign out and the "return to the page you wanted" flow; session survival across a reload; trip create, search, edit and cancel; trips of other people being invisible; planning with AI and reading the itinerary and map page; inviting someone by email, joining from the link, notifications; adding an expense and seeing who owes whom; documents (upload, byte-exact download, delete, refusals); the assistant; analytics; favorites; and that markup in a trip name is shown as text.

## Security tests
`SecurityTests.cs` runs over every route, so a new endpoint cannot quietly skip a check:
- the list of public endpoints is fixed; every other route must answer 401 without a token or with a garbage one;
- a stranger gets 404 on every trip route (and learns nothing about the trip);
- hostile bodies (truncated, wrong types, deeply nested, huge, SQL and script text, NUL bytes) and odd query strings never cause a 5xx;
- forged tokens (wrong key, issuer, audience, expired, `alg=none`, edited payload) are refused, and tokens are accepted only from the `Authorization` header;
- security headers are present on successes, errors and unknown routes; CORS allows only the configured frontend; Swagger and config files are not served; error bodies contain no stack traces or connection strings;
- the client cannot choose server-owned fields (id, status, role).

See [Security.md](Security.md) for the reasoning and what is deliberately left to deployment.

## Known limits
- Real Gemini and Google behaviour is never exercised by tests. Before a release, run once with real keys and read a few itineraries by hand.
- Component tests that run many pages at once can hit the 5 second timeout when the machine is busy; they pass alone. If it happens often, run `npx vitest run --maxWorkers=2`.
- Browser tests run in Chromium only.

The browser tests start the test API on port 5087, the same port as the real API in development. They refuse to reuse a server that is already there (so they cannot write throwaway users into your real database): stop your own API before running `npm run e2e`.
