using System.Security.Cryptography;

namespace EliteLevel.Updates;

public static class ChecksumFile
{
    public static bool TryGetHash(string sumsText, string fileName, out string hex)
    {
        hex = "";
        if (string.IsNullOrEmpty(sumsText) || string.IsNullOrEmpty(fileName))
        {
            return false;
        }

        foreach (var raw in sumsText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length < 66)
            {
                continue;
            }

            var digest = line[..64];
            if (!IsHex(digest))
            {
                continue;
            }

            var rest = line[64..].TrimStart();
            if (rest.StartsWith('*'))
            {
                rest = rest[1..];
            }

            if (rest.Equals(fileName, StringComparison.Ordinal))
            {
                hex = digest.ToLowerInvariant();
                return true;
            }
        }

        return false;
    }

    public static bool Matches(string filePath, string expectedHex)
    {
        if (string.IsNullOrWhiteSpace(expectedHex) || expectedHex.Length != 64 || !IsHex(expectedHex))
        {
            return false;
        }

        var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(filePath))).ToLowerInvariant();
        return actual.Equals(expectedHex.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsHex(string value)
    {
        foreach (var character in value)
        {
            var hex = character is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
            if (!hex)
            {
                return false;
            }
        }

        return value.Length > 0;
    }
}
