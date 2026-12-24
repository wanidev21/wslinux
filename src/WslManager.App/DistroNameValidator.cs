using System.Text;
using WslManager.Core;

namespace WslManager.App;

internal static class DistroNameValidator
{
    private const int MaxLength = 64;

    public static string? Validate(string? name, IEnumerable<string> existingNames) =>
        string.IsNullOrWhiteSpace(name) ? "배포판 이름을 입력하세요." : DistroName.Validate(name, existingNames);

    public static string SuggestUniqueName(string? seed, IEnumerable<string> existingNames)
    {
        var existingSet = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        string sanitized = Sanitize(seed);

        if (!existingSet.Contains(sanitized))
        {
            return sanitized;
        }

        for (int index = 2; index < 10000; index++)
        {
            string suffix = $"-{index}";
            int maxBaseLength = Math.Max(1, MaxLength - suffix.Length);
            string basePart = sanitized.Length > maxBaseLength
                ? sanitized[..maxBaseLength]
                : sanitized;
            string candidate = basePart + suffix;
            if (!existingSet.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"distro-{Guid.NewGuid():N}"[..20];
    }

    public static string ExtractBaseNameFromBackupPath(string filePath)
    {
        string fileName = Path.GetFileName(filePath);
        string[] suffixes = [".tar.gz", ".tar.xz", ".tar", ".vhdx"];
        foreach (string suffix in suffixes)
        {
            if (fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                fileName = fileName[..^suffix.Length];
                break;
            }
        }

        return Sanitize(fileName);
    }

    private static string Sanitize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "distro";
        }

        var builder = new StringBuilder(Math.Min(raw.Length, MaxLength));
        foreach (char ch in raw.Trim())
        {
            if (char.IsAsciiLetterOrDigit(ch) || ch is '.' or '_' or '-')
            {
                builder.Append(ch);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }

            if (builder.Length >= MaxLength)
            {
                break;
            }
        }

        string cleaned = builder.ToString().Trim('-', '_', '.');
        if (cleaned.Length == 0 || !char.IsAsciiLetterOrDigit(cleaned[0]))
        {
            cleaned = cleaned.Length == 0 ? "distro" : "d-" + cleaned;
        }

        if (cleaned.Length > MaxLength)
        {
            cleaned = cleaned[..MaxLength];
        }

        return cleaned;
    }
}
