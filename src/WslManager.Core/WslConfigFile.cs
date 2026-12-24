using System.Text.RegularExpressions;

namespace WslManager.Core;

public static class WslConfigFile
{
    private static readonly Regex Section = new(@"^\s*\[([^]]+)\]", RegexOptions.Compiled);
    private static readonly Regex Key = new(@"^[ \t]*(memory|processors|swap)[ \t]*=[ \t]*([^;#\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private const double GiB = 1024d * 1024 * 1024;

    private static double? Bytes(string text)
    {
        var m = Regex.Match(text.Trim(), @"^(\d+)\s*(B|KB|MB|GB|TB)?$", RegexOptions.IgnoreCase);
        if (!m.Success || !double.TryParse(m.Groups[1].Value, out var n)) return null;
        return n * m.Groups[2].Value.ToUpperInvariant() switch { "KB" => 1024d, "MB" => 1024d * 1024, "GB" => GiB, "TB" => GiB * 1024, _ => 1d };
    }

    /// <summary>화면에 보여줄 GB 값. 0보다 크면 최소 1.</summary>
    private static int? Size(string text)
    {
        if (Bytes(text) is not double bytes || bytes / GiB > int.MaxValue) return null;
        return bytes == 0 ? 0 : (int)Math.Max(1, Math.Round(bytes / GiB, MidpointRounding.AwayFromZero));
    }

    public static ResourceSettings Read(string text)
    {
        int? memory = null, processors = null, swap = null;
        var active = false;
        foreach (var line in text.TrimStart('\uFEFF').Split('\n', '\r'))
        {
            var section = Section.Match(line);
            if (section.Success) { active = section.Groups[1].Value.Trim().Equals("wsl2", StringComparison.OrdinalIgnoreCase); continue; }
            if (!active) continue;
            var key = Key.Match(line);
            if (!key.Success) continue;
            var value = key.Groups[2].Value.Trim();
            switch (key.Groups[1].Value.ToLowerInvariant())
            {
                case "memory": memory = Size(value); break;
                case "swap": swap = Size(value); break;
                case "processors": processors = int.TryParse(value, out var p) ? p : null; break;
            }
        }
        return new(memory, processors, swap);
    }
    public static string Update(string text, ResourceSettings settings)
    {
        var bom = text.StartsWith('\uFEFF') ? "\uFEFF" : "";
        text = text.TrimStart('\uFEFF');
        var parts = Regex.Matches(text, @"[^\r\n]*(?:\r\n|\n|\r|$)").Select(m => m.Value).Where(x => x.Length > 0).ToList();
        var newline = Regex.Match(text, @"\r\n|\n|\r").Value;
        if (newline.Length == 0) newline = "\r\n";
        var active = false;
        var firstSectionEnd = -1;
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < parts.Count; i++)
        {
            var line = parts[i];
            var section = Section.Match(line);
            if (section.Success)
            {
                active = section.Groups[1].Value.Trim().Equals("wsl2", StringComparison.OrdinalIgnoreCase);
                if (active && firstSectionEnd < 0) firstSectionEnd = i + 1;
                continue;
            }
            if (!active) continue;
            var key = Key.Match(line);
            if (!key.Success) continue;
            var name = key.Groups[1].Value;
            if (!found.Add(name)) { parts.RemoveAt(i--); continue; }
            var desired = name.ToLowerInvariant() switch { "memory" => settings.MemoryGb is int m ? $"{m}GB" : null, "processors" => settings.Processors?.ToString(), _ => settings.SwapGb is int s ? $"{s}GB" : null };
            if (desired is null) { parts.RemoveAt(i--); continue; }
            var current = key.Groups[2].Value.Trim();
            if (name.Equals("processors", StringComparison.OrdinalIgnoreCase) ? int.TryParse(current, out var p) && p == settings.Processors : Bytes(current) == (name.Equals("memory", StringComparison.OrdinalIgnoreCase) ? settings.MemoryGb : settings.SwapGb) * GiB) continue;
            var value = key.Groups[2];
            var prefix = line[..value.Index];
            var suffix = line[(value.Index + value.Length)..];
            if (value.Length == 0 && suffix.StartsWith('#') | suffix.StartsWith(';')) suffix = " " + suffix;
            parts[i] = prefix + desired + value.Value[(value.Value.TrimEnd().Length)..] + suffix;
        }
        if (firstSectionEnd < 0)
        {
            if (parts.Count > 0 && !Regex.IsMatch(parts[^1], @"\r\n$|\n$|\r$")) parts[^1] += newline;
            parts.Add("[wsl2]" + newline);
            firstSectionEnd = parts.Count;
        }
        var additions = new List<string>();
        if (settings.MemoryGb is int memory && !found.Contains("memory")) additions.Add($"memory={memory}GB" + newline);
        if (settings.Processors is int processors && !found.Contains("processors")) additions.Add($"processors={processors}" + newline);
        if (settings.SwapGb is int swap && !found.Contains("swap")) additions.Add($"swap={swap}GB" + newline);
        if (additions.Count > 0 && firstSectionEnd > 0 && !Regex.IsMatch(parts[firstSectionEnd - 1], @"\r\n$|\n$|\r$")) parts[firstSectionEnd - 1] += newline;
        parts.InsertRange(firstSectionEnd, additions);
        return bom + string.Concat(parts);
    }
}
