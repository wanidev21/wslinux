using System.Text;
using System.Text.RegularExpressions;

namespace WslManager.App;

internal static partial class DistroNameValidator
{
    private const int MaxLength = 64;

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")]
    private static partial Regex ValidNameRegex();

    public static string? Validate(string? name, IEnumerable<string> existingNames)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "배포판 이름을 입력하세요.";
        }

        if (name.Length > MaxLength)
        {
            return $"이름은 {MaxLength}자 이하로 입력하세요.";
        }

        char first = name[0];
        if (!char.IsAsciiLetterOrDigit(first))
        {
            return "이름은 영문자 또는 숫자로 시작해야 합니다.";
        }

        if (!ValidNameRegex().IsMatch(name))
        {
            return "이름에는 영문자, 숫자, '.', '_', '-'만 사용할 수 있습니다.";
        }

        if (existingNames.Any(existing => string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
        {
            return "이미 같은 이름의 배포판이 있습니다.";
        }

        return null;
    }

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
