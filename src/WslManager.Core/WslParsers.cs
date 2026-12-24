using System.Text.RegularExpressions;

namespace WslManager.Core;

public static class WslParsers
{
    public static IReadOnlyList<OnlineDistro> ParseOnline(string text)
    {
        var result = new List<OnlineDistro>();
        var inTable = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (!inTable) { if (Regex.IsMatch(line, @"^NAME\s+FRIENDLY NAME\s*$", RegexOptions.IgnoreCase)) inTable = true; continue; }
            var match = Regex.Match(line, @"^([^\s]+)\s{2,}(.+)$");
            if (match.Success) result.Add(new(match.Groups[1].Value, match.Groups[2].Value.Trim()));
        }
        return result;
    }
}
