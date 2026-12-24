using System.ComponentModel;
using WslManager.Core;

namespace WslManager.Core.Tests;

/// <summary>실제 프로세스를 띄우지 않는 IProcessRunner. 호출을 기록하고 정해 둔 결과를 돌려준다.</summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    private readonly List<(Func<IReadOnlyList<string>, bool> Match, ProcessResult Result, Action<IReadOnlyList<string>>? Effect)> _rules = [];

    public sealed record Call(string File, IReadOnlyList<string> Args);

    public List<Call> Runs { get; } = [];
    public List<Call> Starts { get; } = [];

    /// <summary>Start에서 Win32Exception을 던질 실행 파일 이름.</summary>
    public HashSet<string> MissingFiles { get; } = [];

    /// <summary>인자에 arg가 들어 있는 호출의 결과를 정한다. 먼저 등록한 규칙이 이긴다. effect로 파일 생성 등을 흉내 낸다.</summary>
    public FakeProcessRunner On(string arg, int exitCode = 0, string stdOut = "", string stdErr = "", Action<IReadOnlyList<string>>? effect = null)
    {
        _rules.Add((a => a.Contains(arg), new ProcessResult(exitCode, stdOut, stdErr), effect));
        return this;
    }

    public int CountOf(string arg) => Runs.Count(c => c.Args.Contains(arg));

    public Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IProgress<string>? output = null, CancellationToken ct = default)
    {
        Runs.Add(new Call(file, args.ToArray()));
        foreach (var (match, result, effect) in _rules)
        {
            if (!match(args)) continue;
            effect?.Invoke(args);
            return Task.FromResult(result);
        }
        return Task.FromResult(new ProcessResult(0, "", ""));
    }

    public void Start(string file, IReadOnlyList<string> args)
    {
        if (MissingFiles.Contains(file)) throw new Win32Exception(2);
        Starts.Add(new Call(file, args.ToArray()));
    }
}