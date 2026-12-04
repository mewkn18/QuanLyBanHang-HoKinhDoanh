using System.Security.Cryptography;
using System.Text;

namespace Server.Services;

public sealed class AppException : Exception
{
    public string Code { get; }
    public AppException(string code, string message) : base(message) => Code = code;
}

public record UserInfo(int Id, string Username, string FullName, string Role, bool Active);

public static class PasswordHasher
{
    public static string NewSalt() => Guid.NewGuid().ToString();

    public static byte[] Hash(string salt, string password)
        => SHA256.HashData(Encoding.Unicode.GetBytes(salt + password));

    public static bool Verify(string salt, string password, byte[] expected)
        => CryptographicOperations.FixedTimeEquals(Hash(salt, password), expected);
}