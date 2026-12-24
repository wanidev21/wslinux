using System.Text.RegularExpressions;

namespace WslManager.Core;

public static class WslConfigFile
{
    private static readonly Regex Section = new(@"^\s*\[([^]]+)\]", RegexOptions.Compiled);
    private static readonly Regex Key = new(@"^\s*(memory|processors|swap)\s*=\s*([^;#]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static int? Size(string text)
    {
        var m = Regex.Match(text.Trim(), @"^(\d+)\s*(B|KB|MB|GB|TB)?$", RegexOptions.IgnoreCase);
        if (!m.Success || !decimal.TryParse(m.Groups[1].Value, out var n)) return null;
        var scale = m.Groups[2].Value.ToUpperInvariant() switch { "" or "B" => 1m, "KB" => 1024m, "MB" => 1024m * 1024, "GB" => 1024m * 1024 * 1024, "TB" => 1024m * 1024 * 1024 * 1024, _ => 1m };
        var bytes = n * scale;
        var gb = bytes == 0 ? 0 : Math.Max(1, Math.Round(bytes / (1024m * 1024 * 1024), 0, MidpointRounding.AwayFromZero));
        return gb > int.MaxValue ? null : (int)gb;
    }
    public static ResourceSettings Read(string text)
    {
        int? memory = null, processors = null, swap = null;
        var active = false;
        foreach (var line in text.TrimStart('\uFEFF').Split('\n'))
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
            if (name.Equals("processors", StringComparison.OrdinalIgnoreCase) ? int.TryParse(current, out var p) && p == settings.Processors : Size(current) == (name.Equals("memory", StringComparison.OrdinalIgnoreCase) ? settings.MemoryGb : settings.SwapGb)) continue;
            var value = key.Groups[2];
            var prefix = line[..value.Index];
            var suffix = line[(value.Index + value.Length)..];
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
