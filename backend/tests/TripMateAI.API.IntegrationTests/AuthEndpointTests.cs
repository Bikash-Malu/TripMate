using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using TripMateAI.Infrastructure.Persistence.Context;

namespace TripMateAI.API.IntegrationTests;

public class AuthEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private const string Pw = "Passw0rd!OK";
    private static int _n;
    private static string NewEmail() => $"user{Interlocked.Increment(ref _n)}@example.com";

    private static async Task<JsonElement> Json(HttpResponseMessage r)
        => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    private async Task<(HttpClient Client, string Email, string Token, string RefreshCookie)> RegisterAsync(string? email = null)
    {
        var client = factory.CreateClient();
        email ??= NewEmail();
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Pw, firstName = "Test", lastName = "User" });
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        var token = (await Json(res)).GetProperty("data").GetProperty("accessToken").GetString()!;
        return (client, email, token, RefreshCookieValue(res));
    }

    private static string RefreshCookieValue(HttpResponseMessage res)
    {
        var header = res.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("tm_refresh="));
        return Regex.Match(header, "tm_refresh=([^;]*)").Groups[1].Value;
    }

    private HttpClient Bare(string? bearer = null, string? refreshCookie = null)
    {
        var c = factory.CreateClient(new() { HandleCookies = false });
        if (bearer is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (refreshCookie is not null) c.DefaultRequestHeaders.Add("Cookie", $"tm_refresh={refreshCookie}");
        return c;
    }

    [Fact]
    public async Task The_refresh_cookie_is_lax_by_default()
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new { email = NewEmail(), password = Pw, firstName = "Ann", lastName = "Lee" });
        res.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("tm_refresh=")).ToLowerInvariant().Should().Contain("samesite=lax");
    }

    [Fact]
    public async Task The_refresh_cookie_can_be_set_to_none_for_a_site_on_another_domain_and_is_then_always_secure()
    {
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Auth:RefreshCookieSameSite", "None")).CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email = NewEmail(), password = Pw, firstName = "Ann", lastName = "Lee" });
        var cookie = res.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("tm_refresh=")).ToLowerInvariant();
        cookie.Should().Contain("samesite=none").And.Contain("secure").And.Contain("httponly");
    }

    [Fact]
    public async Task Register_returns_token_user_and_httponly_cookie_but_no_secrets_in_body()
    {
        var client = factory.CreateClient();
        var email = NewEmail();
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Pw, firstName = "Ann", lastName = "Lee" });

        res.StatusCode.Should().Be(HttpStatusCode.Created);
        var cookie = res.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("tm_refresh="));
        cookie.ToLowerInvariant().Should().Contain("httponly").And.Contain("path=/api/auth");
        var body = await res.Content.ReadAsStringAsync();
        body.ToLowerInvariant().Should().NotContain("refreshtoken").And.NotContain("passwordhash").And.NotContain(Pw);
        var data = JsonDocument.Parse(body).RootElement.GetProperty("data");
        data.GetProperty("user").GetProperty("email").GetString().Should().Be(email);
    }

    [Fact]
    public async Task Password_is_stored_hashed_and_refresh_token_is_stored_hashed()
    {
        var (_, email, _, cookie) = await RegisterAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Email == email);
        user.PasswordHash.Should().NotBe(Pw).And.NotContain(Pw);
        (await db.RefreshTokens.AnyAsync(t => t.TokenHash == cookie)).Should().BeFalse("only the hash is persisted");
    }

    [Theory]
    [InlineData("bad", "Passw0rd!OK")]
    [InlineData("ok@example.com", "weak")]
    public async Task Register_rejects_invalid_input(string email, string password)
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email, password, firstName = "A", lastName = "B" });
        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Json(res)).GetProperty("error").GetProperty("code").GetString().Should().Be("validation_error");
    }

    [Fact]
    public async Task Register_duplicate_email_is_rejected_case_insensitively()
    {
        var (_, email, _, _) = await RegisterAsync();
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email = email.ToUpperInvariant(), password = Pw, firstName = "A", lastName = "B" });
        res.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Login_succeeds_with_correct_credentials()
    {
        var (_, email, _, _) = await RegisterAsync();
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = Pw });
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        res.Headers.GetValues("Set-Cookie").Should().Contain(c => c.StartsWith("tm_refresh="));
    }

    [Fact]
    public async Task Login_failures_are_indistinguishable_for_unknown_user_and_wrong_password()
    {
        var (_, email, _, _) = await RegisterAsync();
        var wrong = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong1234" });
        var unknown = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "Wrong1234" });
        wrong.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unknown.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Json(wrong)).GetProperty("error").GetProperty("message").GetString()
            .Should().Be((await Json(unknown)).GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public async Task Account_locks_after_repeated_failures_even_for_correct_password()
    {
        var (_, email, _, _) = await RegisterAsync();
        var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
            (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong1234" }))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Pw });
        res.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Me_requires_a_valid_token()
    {
        var (_, email, token, _) = await RegisterAsync();
        (await Bare().GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Bare("garbage").GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var ok = await Bare(token).GetAsync("/api/auth/me");
        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(ok)).GetProperty("data").GetProperty("email").GetString().Should().Be(email);
    }

    [Fact]
    public async Task Tampered_token_is_rejected()
    {
        var (_, _, token, _) = await RegisterAsync();
        var parts = token.Split('.');
        var forged = $"{parts[0]}.{parts[1]}.{new string(parts[2].Reverse().ToArray())}";
        (await Bare(forged).GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_rotates_token_and_reuse_revokes_the_whole_chain()
    {
        var (_, _, _, first) = await RegisterAsync();

        var r1 = await Bare(refreshCookie: first).PostAsync("/api/auth/refresh", null);
        r1.StatusCode.Should().Be(HttpStatusCode.OK);
        var second = RefreshCookieValue(r1);
        second.Should().NotBe(first);

        // Replaying the already-rotated token is treated as theft…
        (await Bare(refreshCookie: first).PostAsync("/api/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        // …and the legitimately issued successor is now dead as well.
        (await Bare(refreshCookie: second).PostAsync("/api/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_without_cookie_is_unauthorized()
        => (await Bare().PostAsync("/api/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Logout_revokes_refresh_token()
    {
        var (_, _, _, cookie) = await RegisterAsync();
        (await Bare(refreshCookie: cookie).PostAsync("/api/auth/logout", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Bare(refreshCookie: cookie).PostAsync("/api/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Forgot_password_does_not_reveal_whether_account_exists()
    {
        var (_, email, _, _) = await RegisterAsync();
        var known = await factory.CreateClient().PostAsJsonAsync("/api/auth/forgot-password", new { email });
        var unknown = await factory.CreateClient().PostAsJsonAsync("/api/auth/forgot-password", new { email = "ghost@example.com" });
        known.StatusCode.Should().Be(HttpStatusCode.OK);
        unknown.StatusCode.Should().Be(HttpStatusCode.OK);
        (await known.Content.ReadAsStringAsync()).Should().Be(await unknown.Content.ReadAsStringAsync());
        factory.Emails.Sent.Should().NotContain(e => e.To == "ghost@example.com");
    }

    [Fact]
    public async Task Reset_password_flow_changes_password_is_single_use_and_signs_out_sessions()
    {
        var (_, email, _, oldRefresh) = await RegisterAsync();
        await factory.CreateClient().PostAsJsonAsync("/api/auth/forgot-password", new { email });
        var mail = factory.Emails.Sent.Last(e => e.To == email);
        var token = Uri.UnescapeDataString(Regex.Match(mail.Body, "token=([^\"&]+)").Groups[1].Value);

        const string newPw = "BrandNew123!";
        var reset = await factory.CreateClient().PostAsJsonAsync("/api/auth/reset-password", new { email, token, newPassword = newPw });
        reset.StatusCode.Should().Be(HttpStatusCode.OK);

        (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = Pw })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = newPw })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Bare(refreshCookie: oldRefresh).PostAsync("/api/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var again = await factory.CreateClient().PostAsJsonAsync("/api/auth/reset-password", new { email, token, newPassword = "Another123x!" });
        again.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Reset_password_rejects_wrong_token()
    {
        var (_, email, _, _) = await RegisterAsync();
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/reset-password",
            new { email, token = "not-a-real-token", newPassword = "BrandNew123!" });
        res.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Profile_can_be_updated_and_is_scoped_to_the_caller()
    {
        var (_, _, tokenA, _) = await RegisterAsync();
        var (_, _, tokenB, _) = await RegisterAsync();

        var put = await Bare(tokenA).PutAsJsonAsync("/api/auth/me", new
        {
            firstName = "Changed", lastName = "Name", phoneNumber = "+91 98765 43210",
            bio = "Hiker", homeCity = "Pune", preferredCurrency = "usd",
        });
        put.StatusCode.Should().Be(HttpStatusCode.OK);

        var a = (await Json(await Bare(tokenA).GetAsync("/api/auth/me"))).GetProperty("data");
        a.GetProperty("firstName").GetString().Should().Be("Changed");
        a.GetProperty("preferredCurrency").GetString().Should().Be("USD");
        var b = (await Json(await Bare(tokenB).GetAsync("/api/auth/me"))).GetProperty("data");
        b.GetProperty("firstName").GetString().Should().Be("Test");
    }

    [Fact]
    public async Task Profile_update_validates_input()
    {
        var (_, _, token, _) = await RegisterAsync();
        var res = await Bare(token).PutAsJsonAsync("/api/auth/me", new
            { firstName = "", lastName = "X", phoneNumber = "abc", preferredCurrency = "TOOLONG" });
        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}

public class AuthRateLimitTests
{
    [Fact]
    public async Task Auth_endpoints_are_rate_limited()
    {
        using var factory = new TestFactory { AuthPermitPerMinute = 3 };
        var client = factory.CreateClient();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            codes.Add((await client.PostAsJsonAsync("/api/auth/login", new { email = "x@example.com", password = "Wrong1234" })).StatusCode);

        codes.Take(3).Should().AllBeEquivalentTo(HttpStatusCode.Unauthorized);
        codes.Skip(3).Should().AllBeEquivalentTo(HttpStatusCode.TooManyRequests);
    }
}

