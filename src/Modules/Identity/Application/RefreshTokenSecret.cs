using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace BidHub.Identity.Application;

internal static class RefreshTokenSecret
{
    private const int SizeInBytes = 32;

    public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SizeInBytes));

    public static byte[] Hash(string secret) => SHA256.HashData(Encoding.UTF8.GetBytes(secret));
}
