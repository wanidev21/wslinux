using System.Text.RegularExpressions;

namespace WslManager.Core;

public static class DistroName
{
    public static string? Validate(string name, IEnumerable<string> existing)
    {
        if (string.IsNullOrEmpty(name) || !Regex.IsMatch(name, @"\A[A-Za-z0-9][A-Za-z0-9._-]{0,63}\z")) return "배포판 이름은 영문 또는 숫자로 시작하고 영문, 숫자, 점, 밑줄, 하이픈만 사용할 수 있습니다 (최대 64자).";
        if (name.EndsWith('.') || Regex.IsMatch(name, @"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|\z)", RegexOptions.IgnoreCase)) return "Windows에서 폴더 이름으로 쓸 수 없는 이름입니다.";
        if (existing.Contains(name, StringComparer.OrdinalIgnoreCase)) return "이미 같은 이름의 배포판이 있습니다.";
        return null;
    }
}
