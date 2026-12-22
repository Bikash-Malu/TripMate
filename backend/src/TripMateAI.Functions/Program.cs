using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TripMateAI.Application;
using TripMateAI.Infrastructure.DependencyInjection;

var builder = FunctionsApplication.CreateBuilder(args);

// The same Application and Infrastructure layers as the API: same database, same SMTP sender, same rules.
// Configuration comes from app settings (ConnectionStrings__DefaultConnection, Email__Smtp__*, Jwt__SigningKey, Frontend__BaseUrl).
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplicationInsightsTelemetryWorkerService();
builder.Services.ConfigureFunctionsApplicationInsights();

builder.Build().Run();
