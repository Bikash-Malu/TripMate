using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.Persistence.Context;

/// <summary>Used only by `dotnet ef`. Override the target with the TRIPMATE_CONNECTION environment variable.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("TRIPMATE_CONNECTION")
                 ?? "Server=localhost\\SQLEXPRESS;Database=TripMateAI_Dev;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options;
        return new AppDbContext(options, new NoUser(), new Clock());
    }

    private sealed class NoUser : ICurrentUser { public Guid? UserId => null; public bool IsAuthenticated => false; }
    private sealed class Clock : IDateTimeProvider { public DateTime UtcNow => DateTime.UtcNow; }
}
