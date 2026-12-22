using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using TripMateAI.Application.Interfaces;
using TripMateAI.Infrastructure.DependencyInjection;
using TripMateAI.Infrastructure.ExternalServices.Storage;

namespace TripMateAI.Infrastructure.Tests;

/// <summary>Which file storage the app picks from its settings (local disk vs Azure Blob). No Azure account is contacted.</summary>
public class AzureServicesTests
{
    private static ServiceProvider Build(params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "Server=.;Database=x;Trusted_Connection=True;TrustServerCertificate=True" };
        foreach (var (k, v) in settings) values[k] = v;
        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Files_stay_on_local_disk_until_a_blob_account_is_configured()
        => Build().GetRequiredService<IFileStorage>().Should().BeOfType<LocalFileStorage>();

    [Fact]
    public void Files_go_to_azure_blob_storage_when_an_account_is_configured()
        => Build(("Storage:BlobServiceUri", "https://tripmatestorage3052003.blob.core.windows.net"))
            .GetRequiredService<IFileStorage>().Should().BeOfType<AzureBlobFileStorage>();

    [Theory]
    [InlineData("../evil.pdf")]
    [InlineData("/etc/passwd")]
    [InlineData("folder/0123456789abcdef0123456789abcdef.pdf")]
    [InlineData("")]
    public async Task Blob_storage_rejects_keys_that_are_not_ours_before_any_network_call(string key)
    {
        var storage = new AzureBlobFileStorage(Options.Create(new StorageOptions { BlobServiceUri = "https://unused.blob.core.windows.net", Container = "uploads" }));
        await storage.Invoking(s => s.SaveAsync(key, new MemoryStream([1]), default)).Should().ThrowAsync<ArgumentException>();
        await storage.Invoking(s => s.OpenAsync(key, default)).Should().ThrowAsync<ArgumentException>();
        await storage.Invoking(s => s.DeleteAsync(key, default)).Should().ThrowAsync<ArgumentException>();
    }
}
