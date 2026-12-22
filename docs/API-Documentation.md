# API Documentation

Interactive docs: Swagger UI at `/swagger` (Development). All responses use `{ success, data, error: { code, message, details } }`.
Errors: 400 validation, 401 unauthenticated, 403 forbidden, 404 not found, 422 business rule, 429 rate limited, 500 generic, 502 upstream AI/places failure, 503 feature not configured (missing API key).
Enums are serialized as strings.

## Health
`GET /api/health` is public and returns `{ status: "healthy", utc }`. It does not touch the database; use it for liveness checks.

## Auth (`/api/auth`) - see [Authentication.md](Authentication.md)
`POST register | login | refresh | logout | forgot-password | reset-password`, `GET/PUT me`.

## Profile photo (`/api/profile/photo`) - requires bearer token
`PUT` (multipart `file`; JPG, PNG or WebP, max 2 MB, type checked from the bytes) sets the caller's photo and returns the user; `GET` returns the image (404 when there is none); `DELETE` removes it. Photos are private: each user can only read their own.

## Dashboard (`/api/dashboard`) - requires bearer token
Every figure is computed only from trips the caller is a member of.

| Endpoint | Returns |
|---|---|
| `GET /summary` | trip counts (total, upcoming, completed), distinct travelers, planned budget **per currency**, next 5 upcoming trips, plus actual expenses, pending contributions and favorites |
| `GET /statistics` | 12-month trip counts (5 months back, 6 ahead, zero-filled), top-5 trip budgets, expense categories, payment-status counts |
| `GET /recent-activity?take=10` | latest activity across the caller's trips: trip creation plus the entries of each trip's activity log (see Trips and Members below), newest first |

Notes
- Amounts are never summed across currencies; each currency has its own entry.
- Trip status is derived from dates (`Trip.EffectiveStatus`) unless explicitly Cancelled, Archived or Completed. Archived trips are excluded.
- Expense, contribution, payment-status and favorite-destination fields are all live (Phases 7-9).

## Planner (`/api/planner`) - requires bearer token
| Endpoint | Purpose |
|---|---|
| `GET /options` | selectable interests, paces, accommodation levels, group types, limits (single source of truth for the form) |
| `POST /generate` | validates the request, asks Gemini for an itinerary, then **creates the trip** (caller becomes TripManager) and its itinerary. Returns `201` with the itinerary. Rate limited per user (`RateLimiting:AiPermitPerMinute`, default 5/min). |

Request: `destination, startDate, endDate, budget, currency, groupType, travelers, interests[], pace, accommodation, notes?`.
Rules: start date not in the past, at most 14 days, budget > 0, 1-20 travelers, 1-8 interests from the catalog, notes <= 500 chars.
Nothing is saved if the AI or validation step fails (502 / 400). Places are not looked up or checked anywhere, so there is no map data on the itinerary.

## Itinerary (`/api/trips/{tripId}/itinerary`) - requires bearer token
Reads need trip membership. **Every change needs the TripManager role** (403 for other members). A caller who is not a member gets **404**, so a trip's existence is not revealed.

| Endpoint | Purpose |
|---|---|
| `GET /` | the itinerary: days, items, estimated total, over-budget flag, `yourRole` |
| `POST /regenerate` | replaces all days with a new AI itinerary from the stored preferences (trip dates, budget and destination win). Bumps `version`. A failure leaves the current itinerary untouched. Rate limited. |
| `POST /days/{dayId}/items` | add a stop to a day. |
| `PUT /items/{itemId}` | edit a stop. |
| `DELETE /items/{itemId}` | remove a stop (soft delete) |
| `PUT /order` | apply a complete layout `{ days: [{ dayId, itemIds[] }] }`; items may move between days. Every day and item must appear exactly once or the request is rejected with 422 and nothing changes. |

Item fields: `type` (Attraction, Food, Accommodation, Transport, Activity, Other), `name`, `description`, `startTime` (`HH:mm`), `durationMinutes`, `estimatedCost` (decimal), `address`.

## Trips (`/api/trips`) - requires bearer token
Reads need trip membership; **every change needs the TripManager role** (403 for other members). A caller who is not a member gets **404**.

| Endpoint | Purpose |
|---|---|
| `GET /` | the caller's trips, paged. Query: `search` (name or destination, case-insensitive, `%` and `_` are literal), `status` (`Upcoming, Ongoing, Completed, Cancelled, Archived`), `sort` (`start_desc` default, `start_asc, name_asc, name_desc, created_desc, budget_desc`), `page`, `pageSize` (max 50, default 12). Archived trips are hidden unless `status=Archived`. Returns `{ items, page, pageSize, totalCount, totalPages }`. |
| `POST /` | create a trip without the AI planner (past dates allowed so finished trips can be logged; up to 366 days). Caller becomes TripManager. |
| `GET /{id}` | details: status, dates, budget, members, itinerary summary (`outOfSync` flag), last 20 activity entries, and `availableActions` |
| `PUT /{id}` | edit. Refused (422) while the trip is cancelled or archived. If the start date moves, the itinerary's days move with it; if the trip's length changes the itinerary is flagged `outOfSync` (regenerate to fit). |
| `POST /{id}/cancel \| complete \| archive \| restore` | lifecycle changes, each rule-checked (below) and logged |
| `DELETE /{id}` | soft delete, with its itinerary. `204`. |

Status is derived from the dates (Upcoming, Ongoing, Completed) unless explicitly Cancelled, Completed or Archived.

| Action | Allowed when |
|---|---|
| edit | not cancelled or archived |
| cancel | upcoming or ongoing |
| complete | ongoing, or ended by date but not yet confirmed |
| archive | completed or cancelled |
| restore | cancelled or archived (status is then derived from dates again) |
| delete | always (manager) |

`availableActions` is computed from the same rules and the caller's role, so a client never offers an action the API would refuse (managers get a subset of `edit, complete, cancel, archive, restore, delete`; other members get none).

The dashboard's `recent-activity` now also includes `trip_updated`, `trip_cancelled`, `trip_completed`, `trip_archived` and `trip_restored` entries.

## Members and invitations - requires bearer token
Reads need trip membership; **changes need the TripManager role** (403), except that any member may remove themselves. Non-members get **404**. Changes are refused (422) while the trip is cancelled or archived.

| Endpoint | Purpose |
|---|---|
| `GET /api/trips/{id}/members` | `{ members, invitations, canManage, maxMembers }`. Pending invitations are returned to managers only. `canManage` is false for non-managers and for a cancelled/archived trip. |
| `POST /api/trips/{id}/invitations` | `{ email, role }` (`NormalUser` default, or `TripManager`). Emails a link to `{Frontend:BaseUrl}/invitations/accept?token=...`. Inviting an address that already has a pending invitation re-sends it with a new link (the old one stops working). 422 if the person is already a member or the trip is full. Rate limited per user (`RateLimiting:InvitePermitPerMinute`, default 10/min). |
| `POST /api/trips/{id}/invitations/{invitationId}/resend` | new link, new 7-day lifetime. Rate limited. |
| `DELETE /api/trips/{id}/invitations/{invitationId}` | withdraw a pending invitation |
| `PUT /api/trips/{id}/members/{userId}` | `{ role }`. A trip must keep at least one manager (422). |
| `DELETE /api/trips/{id}/members/{userId}` | manager removes someone, or a member removes themselves (leaves). The last manager cannot be removed (422). `204`. |

All of the above except the last return the fresh `{ members, invitations, canManage, maxMembers }`.

The invitee's side (`/api/invitations`, signed in; the token is sent in the body so it stays out of URLs and logs):

| Endpoint | Purpose |
|---|---|
| `POST /preview` | `{ token }` -> trip name, dates, inviter, role, `state` (`Pending, Expired, Accepted, Rejected, Cancelled`), `matchesYourAccount`, `alreadyMember` |
| `POST /accept` | joins the trip with the invited role. **403 unless the signed-in account's email matches the invited address.** 422 if expired or already used; 404 for an unknown token. Returns `{ tripId, tripName }`. |
| `POST /decline` | closes the invitation. `204`. |

A timer-triggered Azure Function (`TripMateAI.Functions`, daily 06:00) emails everyone who still has an open invitation, linking to `{Frontend:BaseUrl}/notifications`. See `docs/Azure-Deployment.md`.

Activity entries added: `member_invited`, `member_joined`, `member_left`, `member_removed`, `member_role_changed`, `invitation_revoked`, `invitation_declined`.

## Places - requires bearer token

Destination autocomplete and place pictures. The browser only calls these endpoints; the API calls the public sources (no API key, nothing to configure). A source being down never produces an error: the list is empty or `data` is null. Results are cached on the server for 12 hours. Rate limited per user (`RateLimiting:PlacesPermitPerMinute`, default 90/min).

| Endpoint | Behaviour |
|---|---|
| `GET /api/places/search?q=` | Up to 6 `{ name, label, country, latitude, longitude }` from Photon (OpenStreetMap data). Empty for blank or over-long (120+ characters) text. `label` is "Jaipur, Rajasthan, India". |
| `GET /api/places/image?q=` | `{ url, title, pageUrl }` of the best Wikipedia match that has a picture, or `null`. `url` is always an https Wikimedia address. `Cache-Control: private, max-age=86400`. |

The "Open in Maps" links in the itinerary are plain Google Maps search links built in the browser; they need no key.

## Budget and payments - requires bearer token
Reads need trip membership (non-members get **404**); everyone on a trip sees the whole shared pot. Changes are refused (422) while the trip is cancelled or archived; `canManage`/`isOpen` in the responses say when.

| Endpoint | Purpose |
|---|---|
| `GET /api/trips/{id}/budget` | `{ currency, totalBudget, allocated, unallocated, allocations[{ category, amount, percentOfBudget }], canManage }` |
| `PUT /api/trips/{id}/budget` | manager. `{ allocations: [{ category, amount }] }` is the complete set (categories left out are cleared). Categories: `Accommodation, Transportation, Food, Shopping, Activities, Tickets, Other`. Each amount > 0, no duplicates, and the total must not exceed the trip budget (422). |
| `GET /api/trips/{id}/contributions` | `{ members[{ userId, name, isYou, isSet, target, paid, outstanding, status, payments[] }], totalTarget, totalPaid, totalOutstanding, isOpen, canManage }`. `status` is `NotSet, Pending, PartiallyPaid, Paid`. |
| `POST /api/trips/{id}/contributions/split-equally` | manager. Divides the trip budget between current members; leftover cents go to the earliest members so the shares add up exactly. 422 if it would put someone's target below what they have paid. |
| `PUT /api/trips/{id}/contributions/{userId}` | manager. `{ target }` for one member (0 to 100,000,000); cannot go below what is already paid. |
| `POST /api/trips/{id}/contributions/{userId}/payments` | `{ amount, paidOn, note? }`. A member records their own; a manager can record anyone's (403 otherwise). Amount must be > 0 and not more than what is outstanding; `paidOn` cannot be in the future; 422 if no contribution is set yet. |
| `DELETE /api/trips/{id}/contributions/{userId}/payments/{paymentId}` | remove a payment: the member it belongs to, or a manager. |

All of these return the fresh `contributions` (or `budget`) payload. Editing a trip (`PUT /api/trips/{id}`) is refused with 422 if its new budget is lower than the amount already allocated to categories.

Dashboard: `pendingContributions` is what the caller still owes per currency (cancelled trips excluded), and `paymentStatus` counts contributions by status across the caller's active trips. `totalActualExpenses` and `expenseCategories` are filled from Phase 8 expenses (below).

Activity entries added: `budget_updated`, `contributions_split`, `contribution_set`, `payment_recorded`, `payment_voided`.

## Expenses and settlement - requires bearer token
Any member can read and add expenses; the person who added one, or a manager, can edit or delete it (403 otherwise). Non-members get **404**. Changes are refused (422) while the trip is cancelled or archived (`isOpen: false`). Every change returns the fresh payload.

| Endpoint | Purpose |
|---|---|
| `GET /api/trips/{id}/expenses` | `{ currency, total, expenses[], byCategory[{ category, spent, allocated }], isOpen }`. Each expense has `paidBy`, `shares[{ userId, name, amount }]` and `canEdit`. `allocated` comes from the budget breakdown. |
| `POST /api/trips/{id}/expenses` | `{ title, category, amount, paidOn, paidById, note?, splitMode, participants[{ userId, amount? }] }`. `splitMode` `Equal` divides between the participants to the cent; `Exact` needs an amount for each and they must add up to `amount` (422). Payer and participants must be current members; `paidOn` cannot be in the future. |
| `PUT /api/trips/{id}/expenses/{expenseId}` | same body; replaces the details and the split |
| `DELETE /api/trips/{id}/expenses/{expenseId}` | soft delete |
| `GET /api/trips/{id}/settlement` | `{ balances[{ userId, name, isYou, isMember, paid, owed, net }], transfers[{ from, to, amount }], settlements[], isSettled, isOpen }`. `net` > 0 means owed money, < 0 means owes; it already includes recorded settlements. `transfers` is a short list of payments (at most people - 1) that would square everyone. |
| `POST /api/trips/{id}/settlement/payments` | `{ fromUserId, toUserId, amount, paidOn, note? }`: records that one person paid another. By the payer, the receiver or a manager (403 otherwise). Both people must be part of the trip's expenses. |
| `DELETE /api/trips/{id}/settlement/payments/{settlementId}` | remove a recorded payment (the people involved, or a manager) |

Dashboard: `totalActualExpenses` and `expenseCategories` are now real (the group's spending per currency and per category, on active trips). Activity entries added: `expense_added`, `expense_updated`, `expense_removed`, `settlement_recorded`, `settlement_voided`.

## Favorites (`/api/favorites`) - requires bearer token
| Method | Path | Notes |
|---|---|---|
| GET | `/api/favorites` | `{ destinations, trips, maxFavorites }`. Trips you have left are hidden. |
| POST | `/api/favorites/destinations` | Body `{ name, note? }`. Saving the same name again is a no-op. |
| POST | `/api/favorites/trips/{tripId}` | Members only (others get 404). Idempotent. |
| DELETE | `/api/favorites/{id}` | Removes a destination or trip favorite. |

Each user may keep at most 100 favorites (422 beyond that). The dashboard's `favoriteDestinations` shows the 5 most recent saved destinations.

## Notifications (`/api/notifications`) - requires bearer token
| Method | Path | Notes |
|---|---|---|
| GET | `/api/notifications?page&pageSize&unreadOnly` | Paged, newest first, with `unreadCount`. `tripId` is null when the trip is gone or you are no longer a member. |
| GET | `/api/notifications/unread-count` | `{ count }`; the header polls it every 60 seconds. |
| POST | `/api/notifications/{id}/read` | 204. Someone else's notification is 404. |
| POST | `/api/notifications/read-all` | 204. |
| DELETE | `/api/notifications/{id}` | 204. |

Types: `invitation_received`, `member_joined`, `member_left`, `member_removed`, `member_role_changed`, `invitation_declined`, `trip_cancelled`, `trip_completed`, `trip_archived`, `trip_restored`, `trip_deleted`, `contribution_set`, `payment_recorded`, `expense_added`, `settlement_recorded`.

## In-app invitations (`/api/invitations`) - requires bearer token
| Method | Path | Notes |
|---|---|---|
| GET | `/api/invitations` | Pending invitations addressed to your account's email. |
| POST | `/api/invitations/{id}/accept` | Joins the trip; returns `{ tripId, tripName }`. |
| POST | `/api/invitations/{id}/decline` | 204. |

## Documents (`/api/trips/{tripId}/documents`) - requires bearer token
| Method | Path | Notes |
|---|---|---|
| GET | `.../documents` | `{ documents, isOpen, maxBytes, maxDocuments, allowedExtensions }`. Any member. |
| POST | `.../documents` | `multipart/form-data`: `file` and `category` (Ticket, Booking, Insurance, Visa, Identity, Other). Members only, trip must be open. Other members are notified (`document_added`). |
| GET | `.../documents/{id}/download` | The file, always as an attachment with `X-Content-Type-Options: nosniff` and a sandboxing CSP. Works on a closed trip. |
| DELETE | `.../documents/{id}` | The uploader or a manager, trip must be open. Returns the updated list. |

Rules: at most 10 MB per file and 50 documents per trip. Allowed: `.pdf .png .jpg .jpeg .webp .docx .txt`. The extension picks the type and the file's first bytes must agree with it (422 otherwise); the content type served is the server's, never the client's. Non-members get 404 on every document route, and a document is only reachable through its own trip.

## Analytics (`/api/trips/{tripId}`) - requires bearer token, members only
| Method | Path | Notes |
|---|---|---|
| GET | `.../analytics` | In the trip's currency: `budget, spent, remaining` (negative when over), `itineraryEstimate`, averages per day and per person, `byCategory` (spent and budgeted), `byDate`, `byPerson` (paid and share), and `contributions` progress. |

## AI assistant (`POST /api/trips/{tripId}/assistant`) - requires bearer token, members only
Body `{ message, history? }`; reply `{ reply }`. `message` is 1-1000 characters; `history` holds at most 10 earlier turns (`role` is `user` or `assistant`, each at most 2000 characters). Conversations are not stored: the browser sends the recent turns each time. Rate limited with the `ai` policy (429). 503 `not_configured` without a Gemini key, 502 when Gemini fails.
