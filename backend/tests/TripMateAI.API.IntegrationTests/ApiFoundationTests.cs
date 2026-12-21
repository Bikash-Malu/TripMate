using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using TripMateAI.API.Middleware;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.API.IntegrationTests;

public class ApiFoundationTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_returns_envelope()
    {
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Jwt:SigningKey", "test-signing-key-test-signing-key-0123456789").UseSetting("ConnectionStrings:DefaultConnection",
            "Server=.;Database=x;Trusted_Connection=True;TrustServerCertificate=True")).CreateClient();

        var res = await client.GetAsync("/api/health");

        res.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("success").GetBoolean().Should().BeTrue();
        doc.RootElement.GetProperty("data").GetProperty("status").GetString().Should().Be("healthy");
    }

    [Theory]
    [InlineData(typeof(NotFoundException), 404, "not_found")]
    [InlineData(typeof(ForbiddenException), 403, "forbidden")]
    [InlineData(typeof(DomainException), 422, "business_rule_violation")]
    [InlineData(typeof(InvalidOperationException), 500, "server_error")]
    public async Task Middleware_maps_exceptions_without_leaking_details(Type type, int status, string code)
    {
        Exception ex = type == typeof(NotFoundException) ? new NotFoundException("Trip", 1)
            : type == typeof(ForbiddenException) ? new ForbiddenException()
            : type == typeof(DomainException) ? new DomainException("rule")
            : new InvalidOperationException("secret stack detail");

        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        var mw = new ExceptionHandlingMiddleware(_ => throw ex, NullLogger<ExceptionHandlingMiddleware>.Instance);

        await mw.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(status);
        ctx.Response.Body.Position = 0;
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        body.Should().Contain(code).And.NotContain("secret stack detail");
    }
}

