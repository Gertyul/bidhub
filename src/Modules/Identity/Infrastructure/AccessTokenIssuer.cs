using System.Text;
using BidHub.Identity.Application;
using BidHub.Identity.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BidHub.Identity.Infrastructure;

internal sealed class AccessTokenIssuer(IOptions<IdentityModuleOptions> options) : IAccessTokenIssuer
{
    public const string Issuer = "bidhub";
    public const string Audience = "bidhub";
    public const string RoleClaim = "role";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private static readonly JsonWebTokenHandler Handler = new();

    private readonly SigningCredentials _credentials = new(
        CreateKey(options.Value.SigningKey),
        SecurityAlgorithms.HmacSha256);

    public static SymmetricSecurityKey CreateKey(string signingKey) => new(Encoding.UTF8.GetBytes(signingKey));

    public AccessToken Issue(User user, Guid sessionId, DateTimeOffset now)
    {
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds((now + Lifetime).ToUnixTimeSeconds());
        var value = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.Sid] = sessionId.ToString(),
                [RoleClaim] = user.Roles,
            },
            SigningCredentials = _credentials,
        });

        return new AccessToken(value, expiresAt);
    }
}
