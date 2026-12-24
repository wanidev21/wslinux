using System.ComponentModel;
using System.Runtime.InteropServices;
using WslManager.Core;

namespace WslManager.App;

/// <summary>이 PC에서 읽는 값과 앱이 쓰는 경로.</summary>
internal static class HostEnvironment
{
    public static string InstallRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WslManager", "distros");

    public static string WslConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wslconfig");

    public static HostInfo ReadHost() => new(
        GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024.0 * 1024 * 1024),
        Environment.ProcessorCount);

    /// <summary>아직 없는 폴더는 가장 가까운 상위 폴더로 잰다. 네트워크 경로도 된다.</summary>
    public static long FreeBytes(string folder)
    {
        string? existing = Path.GetFullPath(folder);
        while (existing is not null && !Directory.Exists(existing)) existing = Path.GetDirectoryName(existing);
        if (existing is null || !GetDiskFreeSpaceEx(existing, out ulong free, out _, out _))
        {
            throw new WslException($"'{folder}'의 남은 공간을 확인하지 못했습니다.",
                existing is null ? "" : new Win32Exception(Marshal.GetLastWin32Error()).Message);
        }

        return (long)Math.Min(free, long.MaxValue);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceEx(string folder, out ulong freeToCaller, out ulong total, out ulong free);
}