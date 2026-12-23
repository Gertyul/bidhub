using System.Net;
using System.Text;
using BidHub.IntegrationTests.Identity;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class RequestBodyTests(IdentityDatabaseFixture database)
{
    private const int DefaultLimit = 64 * 1024;

    [Theory]
    [InlineData(DefaultLimit, false, HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData(DefaultLimit + 1, false, HttpStatusCode.RequestEntityTooLarge, "payload_too_large")]
    [InlineData(DefaultLimit + 1, true, HttpStatusCode.RequestEntityTooLarge, "payload_too_large")]
    public async Task Body_size_is_limited(int size, bool isChunked, HttpStatusCode expected, string code)
    {
        await using var api = ProtectionApi.Create(database, ProtectionApi.UnavailableRedis);
        api.UseKestrel(0);
        using var client = api.CreateClient();
        const string start = """{"email":"user@example.com","password":""" + "\"";
        const string end = "\"}";
        var json = start + new string('x', size - start.Length - end.Length) + end;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login");
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        request.Headers.TransferEncodingChunked = isChunked;

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(expected, code);
        Assert.False(response.Headers.Contains("Server"));
    }
}
