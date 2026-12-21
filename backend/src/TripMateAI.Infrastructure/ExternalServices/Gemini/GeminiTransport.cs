using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Infrastructure.ExternalServices.Gemini;

/// <summary>The one place that talks HTTP to Gemini: key in a header, retries with backoff on transient errors, no upstream text in errors.</summary>
internal static class GeminiTransport
{
    public static async Task<string> SendAsync(HttpClient http, GeminiOptions opt, JsonObject body, ILogger logger, string failureMessage, CancellationToken ct)
    {
        var url = $"v1beta/models/{Uri.EscapeDataString(opt.Model)}:generateContent";
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
            request.Headers.Add("x-goog-api-key", opt.ApiKey);
            try
            {
                using var response = await http.SendAsync(request, ct);
                if (response.IsSuccessStatusCode) return await response.Content.ReadAsStringAsync(ct);

                var transient = response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.InternalServerError
                    or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;
                logger.LogWarning("Gemini request failed with status {Status} (attempt {Attempt})", (int)response.StatusCode, attempt);
                if (transient && attempt < opt.MaxAttempts) { await Task.Delay(opt.RetryDelayMs * attempt, ct); continue; }
                throw new ExternalServiceException(response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable
                    ? "The AI service is busy right now. Please try again in a moment."
                    : failureMessage);
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Gemini request error (attempt {Attempt})", attempt);
                if (attempt < opt.MaxAttempts) { await Task.Delay(opt.RetryDelayMs * attempt, ct); continue; }
                throw new ExternalServiceException("The AI service could not be reached. Please try again.");
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new ExternalServiceException("The AI service took too long to respond. Please try again.");
            }
        }
    }
}
