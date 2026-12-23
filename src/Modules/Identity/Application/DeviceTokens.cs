using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using BidHub.Identity.Domain;
using Microsoft.Extensions.Options;

namespace BidHub.Identity.Application;

internal sealed record DeviceToken(string Value, DateTimeOffset ExpiresAt);

internal sealed class DeviceTokens(IOptions<IdentityModuleOptions> options, TimeProvider timeProvider)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(180);

    private const string TokenPurpose = "device-token:v1";
    private const string AccountPurpose = "rate-limit-account:v1";
    private const int IdSize = 16;
    private const int PayloadSize = IdSize + sizeof(long);
    private const int TokenSize = PayloadSize + HMACSHA256.HashSizeInBytes;

    private readonly byte[] _key = Encoding.UTF8.GetBytes(options.Value.DeviceKey);

    public DeviceToken Issue(string email, Guid deviceId)
    {
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds((timeProvider.GetUtcNow() + Lifetime).ToUnixTimeSeconds());
        var payload = new byte[PayloadSize];
        deviceId.TryWriteBytes(payload);
        BinaryPrimitives.WriteInt64BigEndian(payload.AsSpan(IdSize), expiresAt.ToUnixTimeSeconds());

        return new DeviceToken(
            Base64Url.EncodeToString([.. payload, .. Sign(TokenPurpose, payload, email)]),
            expiresAt);
    }

    public Guid? FindDeviceId(string? token, string email)
    {
        var bytes = new byte[TokenSize];

        if (token is null
            || token.Length != Base64Url.GetEncodedLength(TokenSize)
            || !Base64Url.TryDecodeFromChars(token, bytes, out var written)
            || written != TokenSize)
        {
            return null;
        }

        var payload = bytes[..PayloadSize];

        if (!CryptographicOperations.FixedTimeEquals(bytes.AsSpan(PayloadSize), Sign(TokenPurpose, payload, email)))
        {
            return null;
        }

        var expiresAt = BinaryPrimitives.ReadInt64BigEndian(payload.AsSpan(IdSize));

        return timeProvider.GetUtcNow().ToUnixTimeSeconds() < expiresAt ? new Guid(payload.AsSpan(0, IdSize)) : null;
    }

    public string GetAccountPartition(string email) => Convert.ToHexStringLower(Sign(AccountPurpose, [], email));

    private byte[] Sign(string purpose, byte[] payload, string email)
    {
        byte[] message =
            [.. Encoding.UTF8.GetBytes(purpose), 0, .. payload, .. Encoding.UTF8.GetBytes(User.NormalizeEmail(email))];

        return HMACSHA256.HashData(_key, message);
    }
}
