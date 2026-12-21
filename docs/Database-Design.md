# Database Design (current)

SQL Server via EF Core 10 code-first. UTC timestamps, `decimal(18,2)` for money, soft delete (`IsDeleted`, global query filter) and audit fields (`CreatedAt/By`, `UpdatedAt/By`) on `AuditableEntity` types.

| Table | Purpose | Key constraints |
|---|---|---|
| Users | Credentials and identity | unique `NormalizedEmail` (includes soft-deleted rows) |
| UserProfiles | 1:1 profile (bio, city, currency, photo key/type/updated time) | unique `UserId`, cascade |
| RefreshTokens | Hashed rotating refresh tokens | unique `TokenHash`, index `UserId`, cascade |
| Trips | Core trip data | index `(StartDate, EndDate)`; status and group type stored as strings |
| TripMembers | Membership with **trip-scoped** role | unique `(TripId, UserId)` among live rows (filtered `IsDeleted = 0`, so a removed member can be re-added); FK to Users is `NO ACTION` |
| BudgetAllocations | Part of a trip's budget set aside for one category | unique `(TripId, Category)` among live rows; cascade from Trips |
| Contributions | What one member owes towards a trip (`Target`) | unique `(TripId, UserId)` among live rows; FK to Users `NO ACTION`; cascade from Trips |
| Payments | Money a member has paid towards their contribution | index `ContributionId`; `RecordedById` FK `NO ACTION`; cascade from Contributions |
| Expenses | A cost one member paid for: title, category, amount, date, `PaidById`, `RecordedById` | index `(TripId, PaidOn)`; FKs to Users `NO ACTION`; cascade from Trips |
| ExpenseShares | What each person owes for an expense (shares add up to the amount) | index `ExpenseId`; cascade from Expenses |
| Settlements | Money one member paid another to settle up | index `TripId`; FKs to Users `NO ACTION`; cascade from Trips |
| Favorites | A saved destination (`Name`, `NormalizedName`, `Note`) or a starred trip (`TripId`) per user | unique filtered `(UserId, NormalizedName)` and `(UserId, TripId)` where not deleted |
| Notifications | In-app message per user: `Type`, `Message` (max 300), optional `TripId`, `ReadAtUtc` | index `(UserId, CreatedAt)` |
| TripDocuments | A file shared with a trip: `FileName` (as shown), `ContentType`, `SizeBytes`, `Category`, `StorageKey` (random name), `UploadedById` | index `TripId`; cascade from Trips; FK to Users `NO ACTION` |
| TripInvitations | Invitation to an email: role, `TokenHash` (SHA-256; the raw token is only emailed), expiry, status, who accepted | unique `TokenHash`, index `(TripId, NormalizedEmail)`; cascade from Trips; FKs to Users `NO ACTION` |
| TripActivities | Append-only history of changes to a trip (updated, cancelled, archived...) with the acting user | index `(TripId, CreatedAt)`; FK to Users `NO ACTION`; cascade from Trips |
| Itineraries | One per trip: summary, source, stored planner preferences (JSON), `Version`, generated-at | unique `TripId`, cascade |
| ItineraryDays | Day of an itinerary (number, date, title, notes) | index `(ItineraryId, DayNumber)` (not unique: regenerated days are soft-deleted, not removed) |
| ItineraryItems | A stop: type, name, time, duration, `EstimatedCost`, address | index `(ItineraryDayId, OrderIndex)` |

Migrations: `InitialAuth`, `AddTripsCore`, `AddItineraries`, `AddTripActivities`, `AddTripInvitations`, `AddBudgetAndContributions`, `AddExpensesAndSettlements`, `AddFavoritesAndNotifications`, `AddTripDocuments`, `AddProfilePhoto`. There is no separate audit table: the history of a trip is `TripActivities`, and every row carries `CreatedAt/UpdatedAt/CreatedBy/UpdatedBy`.

Notes on the itinerary tables
- The `RemovePlaceVerification` migration dropped the old place-lookup columns (coordinates, place id, rating, photo, verification status and note). The app no longer looks places up.
- Regenerating or deleting soft-deletes rows, so earlier versions remain in the database for audit.
- All entity Ids are declared `ValueGeneratedNever` (the application assigns Guids). Without this EF treats a new child added to an already-loaded parent as an existing row and issues an UPDATE.

Notes on trip management
- Trip creation is not duplicated into `TripActivities`: it is derived from the trip row itself (`CreatedAt`, `CreatedBy`).
- Deleting a trip soft-deletes the trip, its members and its itinerary tree; nothing is physically removed. Activity rows are kept but unreachable because they are only read through a live trip.

Notes on members and invitations
- Expiry is derived from `ExpiresAtUtc` (7 days); a pending invitation past it is treated as expired, no job needed. `Status` uses the existing `InvitationStatus` enum (Pending, Accepted, Rejected, Cancelled); `Expired` is derived, never stored.
- Removing a member soft-deletes the `TripMembers` row. That is why the unique index is filtered to live rows.
- Re-inviting an address with a pending invitation replaces its token on the same row (the old link stops working) rather than adding a row.
- The rule "a trip always has at least one manager" and the member cap (50, counting pending invitations on invite) live in `Trip`.

Notes on budget and payments
- All money is in the trip's currency, `decimal(18,2)`, rounded away from zero to cents.
- Payment status (Pending, PartiallyPaid, Paid) is derived from the payments, never stored, so it cannot disagree with them. A member with no contribution row is reported as `NotSet`.
- Voiding a payment and replacing budget allocations soft-delete rows, so history stays in the database.
- Contributions are listed through current membership: someone who leaves drops out of the totals, and their record (payments included) comes back if they rejoin.
- A trip's budget cannot be edited below the sum of its category allocations. Sums over decimals are done in memory because SQLite (used by the integration tests) cannot aggregate them.

Notes on expenses and settlement
- Splits are stored as one `ExpenseShares` row per person, and the domain refuses an expense whose shares do not add up to its amount. Equal splits are cent-exact: the first people take any leftover cents.
- Balances are never stored. They are worked out from expenses and settlements each time (`ExpenseMath`), so editing or voiding either can never leave a stale balance. Editing an expense soft-deletes its old shares.
- Someone who leaves a trip stays in the balances while they are owed or owe money, flagged `isMember: false`, so the others are not left short. They cannot be put into new expenses.
- Dashboard "actual expenses" is the whole trip's spending (what the group spent), per currency, on trips that are not cancelled.

Notes on favorites and notifications
- Favorites are soft-deleted, so the unique indexes only cover live rows and a removed favorite can be saved again. Trip favorites are hidden (not deleted) once the user leaves the trip.
- Notifications are queued through `INotifier` inside the caller's unit of work, so a notification is saved in the same transaction as the change that caused it, and never exists for a change that failed. `IsRead` is derived from `ReadAtUtc`.

Notes on documents
- The database holds only metadata. The bytes live in file storage (`IFileStorage`) under `StorageKey`, a random 32-character name plus the extension, so a user-supplied name is never a path. Locally that is a folder (`Storage:RootPath`, default `App_Data/uploads` under the API's folder); to use cloud storage, implement `IFileStorage` and register it instead.
- Deleting a document soft-deletes the row and removes the file. If saving the row fails after the file was written, the file is deleted again so nothing is left unreachable.
