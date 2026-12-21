namespace TripMateAI.Domain.Exceptions;

/// <summary>A business rule was violated.</summary>
public class DomainException(string message) : Exception(message);

public class NotFoundException(string resource, object key)
    : Exception($"{resource} '{key}' was not found.");

public class ForbiddenException(string message = "You do not have permission to perform this action.")
    : Exception(message);

/// <summary>An upstream dependency (AI model, places provider) failed or returned unusable data.</summary>
public class ExternalServiceException(string message) : Exception(message);

/// <summary>A feature needs configuration (API key) that has not been provided.</summary>
public class FeatureNotConfiguredException(string feature)
    : Exception($"{feature} is not configured on this server.");
