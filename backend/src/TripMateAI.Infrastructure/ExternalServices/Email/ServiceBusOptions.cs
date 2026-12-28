namespace TripMateAI.Infrastructure.ExternalServices.Email;

public sealed class ServiceBusOptions
{
    public const string Section = "ServiceBus";
    /// <summary>For example tripmate-bus-3052003.servicebus.windows.net. Empty means emails are sent directly, not queued. No key is used: the app's managed identity signs in.</summary>
    public string FullyQualifiedNamespace { get; set; } = "";
    public string EmailQueue { get; set; } = "email";
}
