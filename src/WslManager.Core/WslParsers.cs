using System.Net;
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

    /// <summary>`ip -4 route get` 출력에서 내보낼 때 쓰는 주소(src)를 찾는다.</summary>
    public static string? ParseSourceIp(string text)
    {
        var match = Regex.Match(text, @"\bsrc\s+(\d+\.\d+\.\d+\.\d+)(?!\S)");
        return match.Success && IPAddress.TryParse(match.Groups[1].Value, out _) ? match.Groups[1].Value : null;
    }

    /// <summary>`wslinfo --networking-mode` 출력을 해석한다.</summary>
    public static NetworkReach ParseReach(string text) => text.Trim().ToLowerInvariant() switch
    {
        "nat" => NetworkReach.ThisPcOnly,
        "mirrored" => NetworkReach.SameNetwork,
        _ => NetworkReach.Unknown,
    };
}
