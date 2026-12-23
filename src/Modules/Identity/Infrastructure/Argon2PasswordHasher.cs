using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BidHub.Identity.Application;
using NSec.Cryptography;

namespace BidHub.Identity.Infrastructure;

internal sealed partial class Argon2PasswordHasher : IPasswordHasher
{
    private const int MemoryKibibytes = 19456;
    private const int Passes = 2;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public Argon2PasswordHasher()
    {
        DecoyHash = Hash(Convert.ToHexString(RandomNumberGenerator.GetBytes(HashSize)));
    }

    public string DecoyHash { get; }

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Derive(password, salt, MemoryKibibytes, Passes, HashSize);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"$argon2id$v=19$m={MemoryKibibytes},t={Passes},p=1${Encode(salt)}${Encode(hash)}");
    }

    public bool Verify(string password, string passwordHash)
    {
        var match = HashPattern().Match(passwordHash);

        if (!match.Success)
        {
            throw new FormatException("The stored password hash has an unknown format.");
        }

        var expected = Decode(match.Groups["hash"].Value);
        var actual = Derive(
            password,
            Decode(match.Groups["salt"].Value),
            int.Parse(match.Groups["memory"].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["passes"].Value, CultureInfo.InvariantCulture),
            expected.Length);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static byte[] Derive(string password, byte[] salt, int memoryKibibytes, int passes, int size)
    {
        var parameters = new Argon2Parameters
        {
            DegreeOfParallelism = 1,
            MemorySize = memoryKibibytes,
            NumberOfPasses = passes,
        };

        return PasswordBasedKeyDerivationAlgorithm.Argon2id(parameters)
            .DeriveBytes(Encoding.UTF8.GetBytes(password), salt, size);
    }

    private static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=');

    private static byte[] Decode(string value) =>
        Convert.FromBase64String(value.PadRight((value.Length + 3) / 4 * 4, '='));

    [GeneratedRegex(
        @"\A\$argon2id\$v=19\$m=(?<memory>[0-9]+),t=(?<passes>[0-9]+),p=1\$(?<salt>[A-Za-z0-9+/]+)\$(?<hash>[A-Za-z0-9+/]+)\z")]
    private static partial Regex HashPattern();
}
