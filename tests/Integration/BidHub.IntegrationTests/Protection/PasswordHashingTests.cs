using System.Net;
using BidHub.Identity.Application;
using BidHub.IntegrationTests.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class PasswordHashingTests(IdentityDatabaseFixture database)
{
    [Fact]
    public async Task Simultaneous_hashing_is_limited_and_the_rest_is_rejected()
    {
        using var hasher = new BlockingPasswordHasher();
        await using var api = ProtectionApi.Create(
            database,
            ProtectionApi.UnavailableRedis,
            new Dictionary<string, string>
            {
                ["Identity:PasswordHashing:MaxConcurrency"] = "2",
                ["Identity:PasswordHashing:QueueLimit"] = "3",
            },
            services => services.AddSingleton<IPasswordHasher>(hasher));
        using var client = api.CreateApiClient();

        var requests = Enumerable.Range(0, 12)
            .Select(index => Task.Run(() => index % 2 == 0 ? LoginAsync(client) : RegisterAsync(client)))
            .ToList();
        var pending = requests.ToList();

        while (pending.Count > 5)
        {
            var finished = await Task.WhenAny(pending).WaitAsync(
                TimeSpan.FromSeconds(30),
                TestContext.Current.CancellationToken);
            pending.Remove(finished);
            using var rejected = await finished;
            await rejected.AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "server_busy");
            Assert.Equal(TimeSpan.FromSeconds(1), rejected.Headers.RetryAfter?.Delta);
        }

        hasher.Release();

        foreach (var request in pending)
        {
            Assert.Contains(await request.GetStatusAsync(), new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Created });
        }

        Assert.Equal(2, hasher.MaxRunning);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client) =>
        client.LoginFromAsync(ProtectionApi.NewIp(), IdentityApi.NewEmail());

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client) =>
        client.SendAsync(
            HttpMethod.Post,
            "/api/auth/register",
            ProtectionApi.NewIp(),
            new { email = IdentityApi.NewEmail(), password = IdentityApi.Password, displayName = "Test User" });

    private sealed class BlockingPasswordHasher : IPasswordHasher, IDisposable
    {
        private readonly ManualResetEventSlim _released = new();
        private readonly Lock _lock = new();
        private int _running;

        public int MaxRunning { get; private set; }

        public string DecoyHash => "decoy";

        public string Hash(string password) => Run("hash");

        public bool Verify(string password, string passwordHash) => Run(false);

        public void Release() => _released.Set();

        public void Dispose() => _released.Dispose();

        private T Run<T>(T result)
        {
            lock (_lock)
            {
                MaxRunning = Math.Max(MaxRunning, ++_running);
            }

            _released.Wait(TimeSpan.FromSeconds(60));

            lock (_lock)
            {
                _running--;
            }

            return result;
        }
    }
}
