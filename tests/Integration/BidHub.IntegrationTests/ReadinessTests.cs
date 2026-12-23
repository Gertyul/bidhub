using System.Net;
using BidHub.Api;
using BidHub.Realtime;
using BidHub.Worker;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace BidHub.IntegrationTests;

public sealed class ReadinessTests(StoresFixture stores) : IClassFixture<StoresFixture>
{
    [Theory]
    [InlineData("Api")]
    [InlineData("Realtime")]
    [InlineData("Worker")]
    public async Task Process_is_ready_when_its_stores_are_available(string process)
    {
        var (statusCode, body) = await (process switch
        {
            "Api" => GetReadinessAsync<ApiAssembly>(),
            "Realtime" => GetReadinessAsync<RealtimeAssembly>(),
            "Worker" => GetReadinessAsync<WorkerAssembly>(),
            _ => throw new ArgumentOutOfRangeException(nameof(process), process, null),
        });

        Assert.Equal(HttpStatusCode.OK, statusCode);
        Assert.Equal("Healthy", body);
    }

    private async Task<(HttpStatusCode StatusCode, string Body)> GetReadinessAsync<TEntryPoint>()
        where TEntryPoint : class
    {
        await using var root = new WebApplicationFactory<TEntryPoint>();
        await using var factory = root.WithWebHostBuilder(host =>
        {
            foreach (var (key, value) in stores.Settings)
            {
                host.UseSetting(key, value);
            }
        });
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
