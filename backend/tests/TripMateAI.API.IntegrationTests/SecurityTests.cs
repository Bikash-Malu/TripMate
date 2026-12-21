using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TripMateAI.API.IntegrationTests;

/// <summary>Cross-cutting security checks that run over every route, so a new endpoint cannot quietly skip them.</summary>
public class SecurityTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private sealed record Account(HttpClient Client, Guid Id, string Email, string Token);

    private async Task<Account> NewUserAsync()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var email = $"sec{Interlocked.Increment(ref _n)}@example.com";
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "Passw0rd!OK", firstName = "Sec", lastName = "Tester" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var token = data.GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return new(client, data.GetProperty("user").GetProperty("id").GetGuid(), email, token);
    }

    private static async Task<string> TripAsync(Account owner)
    {
        var res = await owner.Client.PostAsJsonAsync("/api/trips", new
        {
            name = "Goa", destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(34), groupType = "Friends",
            budget = 1000, currency = "INR", description = (string?)null,
        });
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetString()!;
    }

    private sealed record Route(string Method, string Template, bool Authorized, bool Anonymous);

    private IReadOnlyList<Route> Routes()
    {
        var source = factory.Services.GetRequiredService<EndpointDataSource>();
        return source.Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>() is not null)
            .SelectMany(e =>
            {
                var methods = e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];
                var auth = e.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0;
                var anon = e.Metadata.GetMetadata<IAllowAnonymous>() is not null;
                return methods.Select(m => new Route(m, "/" + e.RoutePattern.RawText!.TrimStart('/'), auth, anon));
            }).OrderBy(r => r.Template).ThenBy(r => r.Method).ToList();
    }

    // Route values that are a fixed set of words (for example cancel|complete) get the first word; everything else gets a GUID.
    private static string Fill(string template, string? tripId = null)
        => Regex.Replace(template, @"\{(\w+)(:[^}]*)?\??\}", m =>
        {
            if (m.Groups[1].Value == "tripId" && tripId is not null) return tripId;
            var words = Regex.Match(m.Groups[2].Value, @"regex\(\^\(([a-z|]+)\)\$\)");
            return words.Success ? words.Groups[1].Value.Split('|')[0] : Guid.NewGuid().ToString();
        });

    private static HttpRequestMessage Req(string method, string url, HttpContent? content = null) => new(new HttpMethod(method), url) { Content = content };

    // ---- who can call what ----

    // Everything not listed here must sit behind a sign-in. Adding a public endpoint should be a deliberate edit to this list.
    private static readonly string[] Public =
    [
        "POST /api/auth/register", "POST /api/auth/login", "POST /api/auth/refresh", "POST /api/auth/logout",
        "POST /api/auth/forgot-password", "POST /api/auth/reset-password", "GET /api/Health",
    ];

    [Fact]
    public void Only_the_expected_endpoints_are_public()
    {
        var open = Routes().Where(r => !r.Authorized || r.Anonymous).Select(r => $"{r.Method} {r.Template}").ToList();
        open.Should().BeEquivalentTo(Public, "any other route needs [Authorize]");
        Routes().Count.Should().BeGreaterThan(60, "the scan must actually see the controllers");
    }

    [Fact]
    public async Task Every_protected_endpoint_answers_401_without_a_token_and_with_a_bad_one()
    {
        var anon = factory.CreateClient();
        var bad = factory.CreateClient();
        bad.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.jwt");
        foreach (var r in Routes().Where(r => r.Authorized && !r.Anonymous))
        {
            var url = Fill(r.Template);
            (await anon.SendAsync(Req(r.Method, url, r.Method == "GET" ? null : JsonContent.Create(new { })))).StatusCode
                .Should().Be(HttpStatusCode.Unauthorized, $"{r.Method} {r.Template} without a token");
            (await bad.SendAsync(Req(r.Method, url, r.Method == "GET" ? null : JsonContent.Create(new { })))).StatusCode
                .Should().Be(HttpStatusCode.Unauthorized, $"{r.Method} {r.Template} with a garbage token");
        }
    }

    [Fact]
    public async Task A_stranger_cannot_reach_any_trip_route_and_learns_nothing()
    {
        var owner = await NewUserAsync(); var stranger = await NewUserAsync();
        var trip = await TripAsync(owner);
        var checkedRoutes = 0;
        foreach (var r in Routes().Where(r => r.Template.Contains("{tripId") && r.Authorized))
        {
            var url = Fill(r.Template, trip);
            var content = r.Method is "GET" or "DELETE" ? null : JsonContent.Create(new { });
            var res = await stranger.Client.SendAsync(Req(r.Method, url, content));
            var body = await res.Content.ReadAsStringAsync();
            // 404: no such trip as far as they know. 400/415: the request was malformed before any trip was looked at.
            res.StatusCode.Should().BeOneOf([HttpStatusCode.NotFound, HttpStatusCode.BadRequest, HttpStatusCode.UnsupportedMediaType], $"{r.Method} {r.Template}: {body}");
            if (r.Method is "GET" or "DELETE") res.StatusCode.Should().Be(HttpStatusCode.NotFound, $"{r.Method} {r.Template}");
            body.Should().NotContain("Goa", "nothing about the trip may leak");
            checkedRoutes++;
        }
        checkedRoutes.Should().BeGreaterThan(35, "the scan must actually see the trip routes");
    }

    [Fact]
    public async Task The_trip_routes_really_exist_for_the_owner_so_the_stranger_test_means_something()
    {
        var owner = await NewUserAsync();
        var trip = await TripAsync(owner);
        foreach (var path in new[] { "", "/members", "/expenses", "/settlement", "/budget", "/contributions", "/documents", "/analytics", "/itinerary" })
        {
            var res = await owner.Client.GetAsync($"/api/trips/{trip}{path}");
            res.StatusCode.Should().BeOneOf([HttpStatusCode.OK, HttpStatusCode.NotFound], path); // itinerary is 404 until planned
            if (path != "/itinerary") res.StatusCode.Should().Be(HttpStatusCode.OK, path);
        }
    }

    [Fact]
    public void The_swagger_document_can_be_generated_for_every_endpoint()
    {
        // Swagger UI is development-only, so nothing else would notice an action it cannot describe (a 500 on /swagger/v1/swagger.json).
        var doc = factory.Services.GetRequiredService<Swashbuckle.AspNetCore.Swagger.ISwaggerProvider>().GetSwagger("v1");
        doc.Paths.Count.Should().BeGreaterThan(40);
        doc.Paths.Keys.Should().Contain(p => p.EndsWith("/documents"));
    }

    // ---- hostile input ----

    private static readonly (string Name, Func<HttpContent?> Make)[] Bodies =
    [
        ("empty json object", () => JsonContent.Create(new { })),
        ("null", () => new StringContent("null", Encoding.UTF8, "application/json")),
        ("array", () => new StringContent("[1,2,3]", Encoding.UTF8, "application/json")),
        ("string", () => new StringContent("\"hello\"", Encoding.UTF8, "application/json")),
        ("truncated json", () => new StringContent("{\"name\":", Encoding.UTF8, "application/json")),
        ("wrong types", () => new StringContent("{\"name\":123,\"amount\":\"abc\",\"startDate\":\"nope\",\"role\":{},\"items\":\"x\"}", Encoding.UTF8, "application/json")),
        ("deeply nested", () => new StringContent(new string('[', 5000) + new string(']', 5000), Encoding.UTF8, "application/json")),
        ("huge strings", () => JsonContent.Create(new { name = new string('x', 300_000), message = new string('y', 300_000), email = new string('z', 300_000) })),
        ("sql and script text", () => JsonContent.Create(new { name = "'; DROP TABLE Trips;--", title = "<script>alert(1)</script>", message = "\" OR 1=1 --", email = "a@b.c' OR '1'='1" })),
        ("not json", () => new StringContent("name=x&y=z", Encoding.UTF8, "application/x-www-form-urlencoded")),
        ("plain text", () => new StringContent("hello", Encoding.UTF8, "text/plain")),
        ("no body", () => null),
        ("null bytes", () => JsonContent.Create(new { name = "a\0b", title = "\u0000", message = "\uD800" })),
    ];

    [Fact]
    public async Task No_endpoint_answers_with_a_server_error_for_hostile_input()
    {
        var owner = await NewUserAsync();
        var failures = new List<string>();
        foreach (var r in Routes().Where(r => r.Method is "POST" or "PUT" or "PATCH"))
        {
            var trip = await TripAsync(owner);
            // The login limiter is not what is being tested here; skip the rate-limited anonymous routes' repeat attempts.
            foreach (var (name, make) in Bodies)
            {
                var res = await owner.Client.SendAsync(Req(r.Method, Fill(r.Template, trip), make()));
                var status = (int)res.StatusCode;
                if (status >= 500 && status != 502 && status != 503) failures.Add($"{r.Method} {r.Template} with {name}: {status}");
            }
        }
        failures.Should().BeEmpty();
    }

    [Fact]
    public async Task Query_strings_and_route_values_that_make_no_sense_never_cause_a_server_error()
    {
        var owner = await NewUserAsync();
        var trip = await TripAsync(owner);
        var failures = new List<string>();
        var junk = new[] { "?page=-1&pageSize=99999", "?page=abc", "?pageSize=0", "?search=%27%3B--", "?status=<script>", "?sort=%00", "?take=999999999999", "?unreadOnly=maybe" };
        foreach (var r in Routes().Where(r => r.Method == "GET" && r.Authorized))
            foreach (var q in junk)
            {
                var status = (int)(await owner.Client.GetAsync(Fill(r.Template, trip) + q)).StatusCode;
                if (status >= 500) failures.Add($"GET {r.Template}{q}: {status}");
            }
        foreach (var weird in new[] { "/api/trips/not-a-guid", "/api/trips/../../etc/passwd", "/api/trips/" + new string('a', 5000), "/api/%2e%2e/health" })
        {
            var status = (int)(await owner.Client.GetAsync(weird)).StatusCode;
            if (status >= 500) failures.Add($"GET {weird}: {status}");
        }
        failures.Should().BeEmpty();
    }

    [Fact]
    public async Task Text_that_looks_like_an_attack_is_kept_as_plain_data()
    {
        var owner = await NewUserAsync();
        const string evil = "'); DROP TABLE Trips;-- <img src=x onerror=alert(1)>";
        var res = await owner.Client.PostAsJsonAsync("/api/trips", new
        {
            name = evil, destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(31), groupType = "Friends", budget = 10, currency = "INR", description = "\" OR 1=1 --",
        });
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        res.Content.Headers.ContentType!.MediaType.Should().Be("application/json", "never served as HTML");
        var id = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetString();
        var read = JsonDocument.Parse(await (await owner.Client.GetAsync($"/api/trips/{id}")).Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        read.GetProperty("name").GetString().Should().Be(evil);
        (await owner.Client.GetAsync("/api/trips?search=%27%20OR%201%3D1%3B--")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await owner.Client.GetAsync("/api/trips")).StatusCode.Should().Be(HttpStatusCode.OK); // the table is still there
    }

    [Fact]
    public async Task The_client_cannot_choose_server_owned_fields()
    {
        var owner = await NewUserAsync();
        var chosen = Guid.NewGuid();
        var res = await owner.Client.PostAsJsonAsync("/api/trips", new
        {
            id = chosen, name = "Mass", destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(31), groupType = "Friends", budget = 10, currency = "INR",
            status = "Archived", createdBy = Guid.NewGuid(), isDeleted = true, yourRole = "NormalUser",
        });
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        data.GetProperty("id").GetGuid().Should().NotBe(chosen);
        data.GetProperty("status").GetString().Should().NotBe("Archived");
        data.GetProperty("yourRole").GetString().Should().Be("TripManager");

        var reg = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new
        {
            email = "mass@example.com", password = "Passw0rd!OK", firstName = "M", lastName = "A", role = "Admin", isAdmin = true, emailConfirmed = true, id = Guid.NewGuid(),
        });
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // ---- tokens ----

    private static string Mint(Guid userId, string email = "x@example.com", string issuer = "TripMateAI", string audience = "TripMateAI.Client",
        string key = "test-signing-key-test-signing-key-0123456789", DateTime? expires = null, string alg = SecurityAlgorithms.HmacSha256)
        => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("sub", userId.ToString()), new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim("email", email)]),
            Issuer = issuer, Audience = audience, NotBefore = DateTime.UtcNow.AddMinutes(-30), Expires = expires ?? DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), alg),
        });

    private async Task<HttpStatusCode> MeWith(string token)
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await c.GetAsync("/api/auth/me")).StatusCode;
    }

    [Fact]
    public async Task Only_a_correctly_signed_current_token_for_this_service_is_accepted()
    {
        var u = await NewUserAsync();
        (await MeWith(Mint(u.Id))).Should().Be(HttpStatusCode.OK, "the control: a token minted the same way as ours works");

        (await MeWith(Mint(u.Id, key: "another-signing-key-another-signing-key-99"))).Should().Be(HttpStatusCode.Unauthorized, "wrong key");
        (await MeWith(Mint(u.Id, issuer: "Evil"))).Should().Be(HttpStatusCode.Unauthorized, "wrong issuer");
        (await MeWith(Mint(u.Id, audience: "Other.Client"))).Should().Be(HttpStatusCode.Unauthorized, "wrong audience");
        (await MeWith(Mint(u.Id, expires: DateTime.UtcNow.AddMinutes(-5)))).Should().Be(HttpStatusCode.Unauthorized, "expired");
        (await MeWith(Mint(Guid.NewGuid()))).Should().BeOneOf([HttpStatusCode.Unauthorized, HttpStatusCode.NotFound], "a valid token for a user that does not exist");

        var b64 = (string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var none = $"{b64("{\"alg\":\"none\",\"typ\":\"JWT\"}")}.{b64($"{{\"sub\":\"{u.Id}\",\"iss\":\"TripMateAI\",\"aud\":\"TripMateAI.Client\",\"exp\":{DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()}}}")}.";
        (await MeWith(none)).Should().Be(HttpStatusCode.Unauthorized, "alg=none must never be honoured");

        var parts = u.Token.Split('.');
        (await MeWith($"{parts[0]}.{parts[1]}.{parts[2][..^3]}AAA")).Should().Be(HttpStatusCode.Unauthorized, "tampered signature");
        var other = await NewUserAsync();
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1])).Replace(u.Id.ToString(), other.Id.ToString());
        payload.Should().Contain(other.Id.ToString(), "the edit must have changed something");
        var swapped = $"{parts[0]}.{Base64UrlEncoder.Encode(payload)}.{parts[2]}";
        (await MeWith(swapped)).Should().Be(HttpStatusCode.Unauthorized, "payload edited to impersonate someone else");
    }

    [Fact]
    public async Task The_token_is_only_read_from_the_authorization_header()
    {
        var u = await NewUserAsync();
        var c = factory.CreateClient();
        (await c.GetAsync($"/api/auth/me?access_token={u.Token}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a token in a URL would end up in logs");
        var req = Req("GET", "/api/auth/me"); req.Headers.Add("Cookie", $"access_token={u.Token}");
        (await c.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- headers, CORS, exposure ----

    [Fact]
    public async Task Responses_carry_security_headers_including_errors_and_unknown_routes()
    {
        var u = await NewUserAsync();
        foreach (var res in new[]
        {
            await u.Client.GetAsync("/api/trips"),                      // success
            await factory.CreateClient().GetAsync("/api/trips"),        // 401
            await u.Client.GetAsync($"/api/trips/{Guid.NewGuid()}"),    // 404 from the error handler (it clears the response first)
            await u.Client.PostAsync("/api/trips", new StringContent("{bad", Encoding.UTF8, "application/json")), // 400
            await u.Client.GetAsync("/nothing-here"),                   // no route at all
        })
        {
            res.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
            res.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
            res.Headers.GetValues("Referrer-Policy").Should().Equal("no-referrer");
            res.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("default-src 'none'").And.Contain("frame-ancestors 'none'");
            res.Headers.Contains("Permissions-Policy").Should().BeTrue();
        }
        (await u.Client.GetAsync("/api/trips")).Headers.CacheControl!.NoStore.Should().BeTrue("personal data must not be cached");
    }

    [Fact]
    public async Task A_document_download_keeps_its_stricter_headers()
    {
        var u = await NewUserAsync(); var trip = await TripAsync(u);
        var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.4\nx")), "file", "t.pdf" }, { new StringContent("Ticket"), "category" } };
        var list = JsonDocument.Parse(await (await u.Client.PostAsync($"/api/trips/{trip}/documents", form)).Content.ReadAsStringAsync()).RootElement;
        var id = list.GetProperty("data").GetProperty("documents")[0].GetProperty("id").GetString();
        var dl = await u.Client.GetAsync($"/api/trips/{trip}/documents/{id}/download");
        dl.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("sandbox");
        dl.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        dl.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
    }

    [Fact]
    public async Task Only_the_configured_frontend_may_make_credentialed_cross_origin_calls()
    {
        async Task<HttpResponseMessage> Preflight(string origin)
        {
            var req = Req("OPTIONS", "/api/trips");
            req.Headers.Add("Origin", origin); req.Headers.Add("Access-Control-Request-Method", "GET"); req.Headers.Add("Access-Control-Request-Headers", "authorization");
            return await factory.CreateClient().SendAsync(req);
        }
        var good = await Preflight("http://localhost:5173");
        good.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("http://localhost:5173");
        good.Headers.GetValues("Access-Control-Allow-Credentials").Should().Equal("true");
        foreach (var evil in new[] { "https://evil.example", "http://localhost:5174", "null", "http://localhost:5173.evil.example" })
            (await Preflight(evil)).Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse($"origin {evil}");
    }

    [Theory]
    [InlineData("/swagger/index.html")]
    [InlineData("/swagger/v1/swagger.json")]
    [InlineData("/.env")]
    [InlineData("/appsettings.json")]
    [InlineData("/App_Data/uploads")]
    public async Task Internals_are_not_served(string path)
        => (await factory.CreateClient().GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.NotFound);

    [Fact]
    public async Task Error_bodies_never_contain_stack_traces_or_connection_details()
    {
        var u = await NewUserAsync();
        var bodies = new List<string>
        {
            await (await u.Client.GetAsync($"/api/trips/{Guid.NewGuid()}")).Content.ReadAsStringAsync(),
            await (await u.Client.PostAsync("/api/trips", new StringContent("{bad", Encoding.UTF8, "application/json"))).Content.ReadAsStringAsync(),
            await (await u.Client.PostAsJsonAsync("/api/trips", new { name = "" })).Content.ReadAsStringAsync(),
            await (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "x" })).Content.ReadAsStringAsync(),
        };
        foreach (var b in bodies) b.Should().NotContainAny(" at TripMateAI", "System.", "Microsoft.", "Server=", "Password=", "StackTrace", ".cs:line");
    }
}
