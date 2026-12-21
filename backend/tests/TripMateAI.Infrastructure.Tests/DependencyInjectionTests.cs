using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TripMateAI.Application.Interfaces;
using TripMateAI.Infrastructure.DependencyInjection;
using TripMateAI.Infrastructure.Persistence.Context;

namespace TripMateAI.Infrastructure.Tests;

public class DependencyInjectionTests
{
    private static IConfiguration Config(string? cs) => new ConfigurationBuilder()
        .AddInMemoryCollection(cs is null ? [] : new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = cs })
        .Build();

    [Fact]
    public void Resolves_DbContext_and_abstraction()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddInfrastructure(Config("Server=.;Database=x;Trusted_Connection=True;TrustServerCertificate=True"));
        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        scope.ServiceProvider.GetRequiredService<IAppDbContext>().Should().BeOfType<AppDbContext>();
    }

    [Fact]
    public void Fails_fast_without_connection_string()
    {
        var act = () => new ServiceCollection().AddInfrastructure(Config(null));
        act.Should().Throw<InvalidOperationException>();
    }
}
