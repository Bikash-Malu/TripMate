namespace TripMateAI.Infrastructure.ExternalServices.Gemini;

public sealed class GeminiOptions
{
    public const string Section = "Gemini";
    /// <summary>Set via user-secrets or environment (Gemini__ApiKey); never committed.</summary>
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/";
    public int TimeoutSeconds { get; set; } = 90;
    public int RetryDelayMs { get; set; } = 1500;
    /// <summary>Total tries for a transient failure (429/5xx/network). Gemini often returns 503 when overloaded, so one retry is not enough.</summary>
    public int MaxAttempts { get; set; } = 4;
    public int MaxOutputTokens { get; set; } = 24000;
    public int AssistantMaxOutputTokens { get; set; } = 1500;
}
