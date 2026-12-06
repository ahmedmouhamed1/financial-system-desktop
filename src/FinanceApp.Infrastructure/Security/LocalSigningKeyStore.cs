using System.Security.Cryptography;

namespace FinanceApp.Infrastructure.Security;

/// <summary>
/// Every install gets its own random JWT signing key, kept next to the database.
///
/// The shipped appsettings.json contains a placeholder key. If that placeholder were used, every install in
/// the world would share one public key and anyone who can reach the local API could forge an Admin token.
/// When the configured key is the placeholder (or empty), a 512-bit key is generated on first start and
/// reused afterwards. An explicit key in configuration (LAN mode, tests) is left untouched.
/// </summary>
public static class LocalSigningKeyStore
{
    public const string PlaceholderPrefix = "CHANGE-THIS";
    private const string FileName = "jwt-signing.key";

    public static bool IsPlaceholder(string? key) =>
        string.IsNullOrWhiteSpace(key) || key.StartsWith(PlaceholderPrefix, StringComparison.Ordinal);

    public static string GetOrCreate(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        var path = Path.Combine(dataDirectory, FileName);

        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path).Trim();
            if (existing.Length >= 32)
            {
                return existing;
            }
        }

        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        // Write to a temp file first so a crash never leaves a half-written key behind.
        var temp = path + ".tmp";
        File.WriteAllText(temp, key);
        File.Move(temp, path, overwrite: true);
        return key;
    }
}
