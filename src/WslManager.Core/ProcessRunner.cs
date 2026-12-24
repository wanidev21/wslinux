using System.Diagnostics;
using System.Text;

namespace WslManager.Core;

public sealed class ProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IProgress<string>? output = null, CancellationToken ct = default)
    {
        var info = CreateInfo(file, args);
        info.CreateNoWindow = true;
        info.RedirectStandardInput = true;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        info.StandardOutputEncoding = Encoding.UTF8;
        info.StandardErrorEncoding = Encoding.UTF8;
        info.Environment["WSL_UTF8"] = "1";

        using var process = new Process { StartInfo = info };
        process.Start();
        process.StandardInput.Close(); // 입력을 기다리며 멈추지 않게 한다

        // 두 스트림을 동시에 비워야 파이프 버퍼가 차서 멈추지 않는다.
        var stdOut = ReadLinesAsync(process.StandardOutput, output);
        var stdErr = ReadLinesAsync(process.StandardError, output);
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
        return new ProcessResult(process.ExitCode, await stdOut.ConfigureAwait(false), await stdErr.ConfigureAwait(false));
    }

    public void Start(string file, IReadOnlyList<string> args)
    {
        using var process = Process.Start(CreateInfo(file, args));
    }

    private static ProcessStartInfo CreateInfo(string file, IReadOnlyList<string> args)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return info;
    }

    private static async Task<string> ReadLinesAsync(StreamReader reader, IProgress<string>? output)
    {
        var text = new StringBuilder();
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            text.AppendLine(line);
            if (!string.IsNullOrWhiteSpace(line)) output?.Report(line);
        }
        return text.ToString();
    }
}