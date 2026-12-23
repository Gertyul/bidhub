namespace BidHub.Identity.Application;

internal interface IPasswordHasher
{
    string DecoyHash { get; }

    string Hash(string password);

    bool Verify(string password, string passwordHash);
}
