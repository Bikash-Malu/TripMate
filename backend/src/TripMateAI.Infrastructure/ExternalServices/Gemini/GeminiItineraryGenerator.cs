using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Infrastructure.ExternalServices.Gemini;

/// <summary>Calls the Gemini REST API in JSON mode with a response schema. The API key goes in a header, never the URL or logs.</summary>
public sealed class GeminiItineraryGenerator
    : IItineraryGenerator
{
    private readonly HttpClient _http;
    private readonly IOptions<GeminiOptions> _options;
    private readonly ILogger<GeminiItineraryGenerator> _logger;

    public GeminiItineraryGenerator(HttpClient http, IOptions<GeminiOptions> options, ILogger<GeminiItineraryGenerator> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static readonly JsonNode Schema = JsonNode.Parse("""
        {
          "type": "OBJECT",
          "required": ["tripTitle", "summary", "days"],
          "properties": {
            "tripTitle": { "type": "STRING" },
            "summary": { "type": "STRING" },
            "days": {
              "type": "ARRAY",
              "items": {
                "type": "OBJECT",
                "required": ["title", "items"],
                "properties": {
                  "title": { "type": "STRING" },
                  "notes": { "type": "STRING", "nullable": true },
                  "items": {
                    "type": "ARRAY",
                    "items": {
                      "type": "OBJECT",
                      "required": ["type", "name", "estimatedCost"],
                      "properties": {
                        "type": { "type": "STRING", "format": "enum", "enum": ["Attraction", "Food", "Accommodation", "Transport", "Activity", "Other"] },
                        "name": { "type": "STRING" },
                        "description": { "type": "STRING", "nullable": true },
                        "startTime": { "type": "STRING", "nullable": true },
                        "durationMinutes": { "type": "INTEGER", "nullable": true },
                        "estimatedCost": { "type": "NUMBER" },
                        "address": { "type": "STRING", "nullable": true }
                      }
                    }
                  }
                }
              }
            }
          }
        }
        """)!;

    public async Task<AiItinerary> GenerateAsync(PlannerPreferences preferences, CancellationToken ct)
    {
        var opt = _options.Value;
        if (string.IsNullOrWhiteSpace(opt.ApiKey)) throw new FeatureNotConfiguredException("AI itinerary generation");

        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = PlannerPrompt.System }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = PlannerPrompt.User(preferences) }),
            }),
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = 0.7,
                ["maxOutputTokens"] = opt.MaxOutputTokens,
                ["responseMimeType"] = "application/json",
                ["responseSchema"] = Schema.DeepClone(),
            },
        };

        var json = await SendAsync(opt, body, ct);
        return Parse(json);
    }

    private Task<string> SendAsync(GeminiOptions opt, JsonObject body, CancellationToken ct)
        => GeminiTransport.SendAsync(_http, opt, body, _logger, "The AI service could not generate an itinerary. Please try again.", ct);

    internal static AiItinerary Parse(string responseJson)
    {
        try
        {
            var root = JsonNode.Parse(responseJson);
            var candidate = root?["candidates"]?.AsArray().FirstOrDefault();
            if (candidate is null)
                throw new ExternalServiceException(root?["promptFeedback"]?["blockReason"] is not null
                    ? "The AI declined to plan this trip. Try different wording."
                    : "The AI returned no result. Please try again.");
            var finish = candidate["finishReason"]?.GetValue<string>();
            if (finish is not (null or "STOP"))
                throw new ExternalServiceException("The AI could not finish the itinerary. Try a shorter trip or fewer interests.");

            var text = string.Concat(candidate["content"]?["parts"]?.AsArray().Select(p => p?["text"]?.GetValue<string>()) ?? []);
            var payload = JsonSerializer.Deserialize<Payload>(text, Web)
                          ?? throw new ExternalServiceException("The AI returned an unreadable itinerary. Please try again.");

            return new AiItinerary(payload.TripTitle, payload.Summary ?? "",
                (payload.Days ?? []).Select(d => new AiDay(d.Title ?? "", d.Notes,
                    (d.Items ?? []).Select(i => new AiItem(
                        Enum.TryParse<ItineraryItemType>(i.Type, true, out var t) ? t : ItineraryItemType.Other,
                        i.Name ?? "", i.Description, i.StartTime,
                        i.DurationMinutes is { } m and >= 0 and <= int.MaxValue ? (int)Math.Round(m) : null,
                        ToMoney(i.EstimatedCost), i.Address)).ToList())).ToList());
        }
        catch (JsonException)
        {
            throw new ExternalServiceException("The AI returned an unreadable itinerary. Please try again.");
        }
    }

    // Out-of-range values become an invalid cost that the application-level validator rejects.
    private static decimal ToMoney(double v) => double.IsFinite(v) && Math.Abs(v) < 1e15 ? (decimal)v : -1m;

    private sealed record Payload(string? TripTitle, string? Summary, List<PayloadDay>? Days);
    private sealed record PayloadDay(string? Title, string? Notes, List<PayloadItem>? Items);
    private sealed record PayloadItem(string? Type, string? Name, string? Description, string? StartTime,
        double? DurationMinutes, double EstimatedCost, string? Address);
}
