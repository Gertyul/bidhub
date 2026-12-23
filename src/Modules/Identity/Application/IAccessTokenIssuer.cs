using BidHub.Identity.Domain;

namespace BidHub.Identity.Application;

internal interface IAccessTokenIssuer
{
    AccessToken Issue(User user, Guid sessionId, DateTimeOffset now);
}

internal sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
