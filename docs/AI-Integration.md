# AI Integration

Itinerary planning uses **Gemini** to draft a plan. The guiding rule: the model's output is a suggestion, never a source of facts. There is no place lookup, map or photo step: nothing is called after the model answers, so generation takes only as long as Gemini does.

## Flow (`POST /api/planner/generate`)
1. Validate the request (FluentValidation). Nothing external is called if it is invalid.
2. `IItineraryGenerator` (Gemini) is asked for JSON that matches a response schema.
3. `AiItineraryValidator` checks and cleans the result. If it is unusable the call is retried once, then the request fails with 502 and **nothing is saved**.
4. Dates are assigned from the trip's start date; dates in the model output are ignored.
5. The trip, its itinerary, days and items are saved in a single transaction. The caller becomes TripManager.

Regeneration repeats steps 2-5 against the stored preferences, replacing the days only if everything succeeds.

## What is never trusted from the AI
| Data | Handling |
|---|---|
| Coordinates, place IDs, photo links | Not in the schema, so they cannot be requested, and the app does not store them at all. |
| Dates | Computed by the server. |
| Number of days | Must equal the requested count, else rejected. |
| Costs | Rejected if negative or absurd; kept as `decimal`; shown as estimates, with an over-budget flag. |
| Text | Trimmed to column limits, empty items dropped, at most 10 items per day. |
| Item type | Unknown values become `Other`. |

## Safety and cost controls
- **API keys** are read from configuration (user-secrets / environment) and sent in headers, never in URLs. They are not logged; error messages returned to clients never include upstream response bodies.
- **Prompt injection:** the user's free-text notes are placed between `<user_notes>` tags with angle brackets stripped, and the system prompt says to treat them as data. Even if the model were persuaded, its output still has to pass the schema and validator above.
- **Rate limiting:** policy `ai` (default 5 requests/minute per signed-in user) on generate and regenerate.
- **Timeouts and retries:** Gemini 90 s per try with up to 4 tries (`Gemini:MaxAttempts`, backoff 1.5 s, 3 s, 4.5 s) on 429/5xx or network error, because Gemini often returns 503 when overloaded.
- **Privacy:** prompts contain only destination, dates, budget and preferences, never names, emails or other account data.

## Configuration
| Key | Default | Notes |
|---|---|---|
| `Gemini:ApiKey` | none | required for generation; missing gives 503 `not_configured` |
| `Gemini:Model` | `gemini-3.5-flash-lite` | |
| `Gemini:TimeoutSeconds` / `RetryDelayMs` / `MaxOutputTokens` | 90 / 1500 / 24000 | |
| `RateLimiting:AiPermitPerMinute` | 5 | |

## Testing
No test calls Gemini. Unit tests drive the real `GeminiItineraryGenerator` through a scripted HTTP handler (success, retries, blocked/truncated output, garbage, timeouts, key placement). Integration tests replace the interfaces with fakes. Before release, run once with real keys and review a few itineraries by hand; the prompt is the part most likely to need tuning.

## Not done yet
- Places are not checked against any maps service, so the AI may name a place that does not exist or get an address wrong. The itinerary page does not claim otherwise; check before you book.
- Concurrent edits are last-write-wins; no optimistic concurrency token yet.

## Trip assistant (Phase 10)
`POST /api/trips/{id}/assistant` answers questions about one trip with Gemini (`GeminiTripAssistant`, sharing `GeminiTransport` with the planner: key in a header, retries with backoff on transient errors, no upstream text in errors).
- **What the model sees:** trip name, destination, dates, traveler count, budget and the itinerary (stop names, times, estimated costs), cut at about 12,000 characters. It sees no names, emails or other account data (an integration test checks this).
- **Prompt injection:** the trip text and every user turn are sent inside `<trip>` / `<user_message>` tags with angle brackets stripped, and the system prompt says they are data. Earlier assistant turns are replayed as the model's own.
- **Limits:** message 1000 characters, 10 earlier turns of 2000 each, `ai` rate limit, `Gemini:AssistantMaxOutputTokens` (default 1500). A long answer is cut off and marked with an ellipsis; a safety block becomes a polite 502.
- **Not stored:** nothing is persisted, so there is no chat history to leak or clean up.
- It cannot book or change anything, and the prompt tells it not to invent addresses, hours or live prices.
