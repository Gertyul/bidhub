using BidHub.Api;
using BidHub.Identity.Application;
using BidHub.Identity.Domain;
using BidHub.Identity.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace BidHub.IntegrationTests.Identity;

internal sealed class IdentityApi(
    string connectionString,
    string environment = "Development",
    IReadOnlyDictionary<string, string>? settings = null,
    Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<ApiAssembly>
{
    public const string Password = "correct horse battery staple";

    public AdjustableTimeProvider Time { get; } = new();

    public HttpClient CreateApiClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });

    public async Task<string> CreateUserAsync(string role = Role.Buyer)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var user = User.Create(NewEmail(), "Test User", hasher.Hash(Password), role, Time.GetUtcNow());
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return user.Email;
    }

    public async Task<T> QueryAsync<T>(Func<IdentityDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();

        return await query(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());
    }

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Postgres", connectionString);
        builder.UseSetting("ConnectionStrings:Mongo", "mongodb://unused.invalid");
        builder.UseSetting("ConnectionStrings:Redis", "unused.invalid");

        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Time);
            configureServices?.Invoke(services);
        });
    }
}
