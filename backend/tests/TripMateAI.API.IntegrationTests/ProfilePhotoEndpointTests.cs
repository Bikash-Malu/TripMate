using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace TripMateAI.API.IntegrationTests;

public class ProfilePhotoEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46];

    private async Task<HttpClient> NewUserAsync()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"photo{Interlocked.Increment(ref _n)}@example.com", password = "Passw0rd!OK", firstName = "Pho", lastName = "To" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return client;
    }

    private int Photos() => factory.Storage.Files.Keys.Count(k => k.EndsWith(".png") || k.EndsWith(".jpg") || k.EndsWith(".webp"));

    private static Task<HttpResponseMessage> Upload(HttpClient c, byte[] bytes, string name = "me.png")
        => c.PutAsync("/api/profile/photo", new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", name } });

    private static async Task<JsonElement> User(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        r.StatusCode.Should().Be(HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    [Fact]
    public async Task The_photo_endpoints_need_a_signed_in_user()
    {
        var anon = factory.CreateClient();
        (await anon.GetAsync("/api/profile/photo")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Upload(anon, Png)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anon.DeleteAsync("/api/profile/photo")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_user_can_upload_read_replace_and_remove_their_photo()
    {
        var c = await NewUserAsync();
        (await c.GetAsync("/api/profile/photo")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await User(await c.GetAsync("/api/auth/me"))).GetProperty("photoUpdatedAtUtc").ValueKind.Should().Be(JsonValueKind.Null);

        var user = await User(await Upload(c, Png));
        user.GetProperty("photoUpdatedAtUtc").ValueKind.Should().Be(JsonValueKind.String);

        var get = await c.GetAsync("/api/profile/photo");
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        get.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await get.Content.ReadAsByteArrayAsync()).Should().Equal(Png);

        // A replacement keeps one file, not two.
        var before = Photos();
        await User(await Upload(c, Jpeg, "me.jpg"));
        Photos().Should().Be(before);
        (await c.GetAsync("/api/profile/photo")).Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");

        (await User(await c.DeleteAsync("/api/profile/photo"))).GetProperty("photoUpdatedAtUtc").ValueKind.Should().Be(JsonValueKind.Null);
        (await c.GetAsync("/api/profile/photo")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        Photos().Should().Be(before - 1);
    }

    [Fact]
    public async Task Only_real_images_are_accepted_whatever_the_file_is_called()
    {
        var c = await NewUserAsync();
        (await Upload(c, "<html>not an image</html>"u8.ToArray(), "me.png")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Upload(c, "%PDF-1.4"u8.ToArray(), "me.jpg")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await c.PutAsync("/api/profile/photo", new MultipartFormDataContent())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_photo_over_2_MB_is_rejected()
    {
        var c = await NewUserAsync();
        var big = new byte[2 * 1024 * 1024 + 1];
        Png.CopyTo(big, 0);
        (await Upload(c, big)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var exactly = new byte[2 * 1024 * 1024];
        Png.CopyTo(exactly, 0);
        (await Upload(c, exactly)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Photos_are_private_to_their_owner()
    {
        var a = await NewUserAsync();
        var b = await NewUserAsync();
        await User(await Upload(a, Png));
        (await b.GetAsync("/api/profile/photo")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
