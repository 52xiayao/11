using System.Diagnostics;
using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Execution;

/// <summary>执行层 - 系统命令。只执行 step，不做任何决策。</summary>
public sealed class SystemCommandExecutor : IStepExecutor
{
    public bool CanHandle(Step step) => step.OperationType == OperationType.System;

    public async Task<StepResult> ExecuteAsync(Step step, StepExecutionContext ctx, CancellationToken ct = default)
    {
        var command = step.Get("command", string.Empty);
        if (string.IsNullOrWhiteSpace(command))
            return StepResult.Fail("缺少 command 参数", retryable: false);

        var timeoutMs = step.Get("timeoutMs", 30_000);
        var cwd = step.Get("cwd", ctx.WorkingDirectory);

        var (fileName, args) = SplitShell(command);
        var psi = new ProcessStartInfo(fileName, args)
        {
            WorkingDirectory = cwd,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var (k, v) in ExtractEnv(step)) psi.Environment[k] = v;

        using var p = new Process { StartInfo = psi };
        if (!p.Start()) return StepResult.Fail("无法启动进程", retryable: false);

        var stdoutTask = p.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = p.StandardError.ReadToEndAsync(ct);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        try
        {
            await p.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            return StepResult.Fail($"命令超时（{timeoutMs}ms）：{command}", retryable: true);
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        var output = stdout.Trim();
        if (p.ExitCode != 0)
            return StepResult.Fail($"exit={p.ExitCode} stderr={stderr.Trim()}", retryable: true);

        return StepResult.Ok(string.IsNullOrEmpty(output) ? $"exit=0" : output);
    }

    /// <summary>用 /bin -c 包裹，支持管道与重定向。</summary>
    private static (string file, string args) SplitShell(string command)
    {
        if (OperatingSystem.IsWindows())
            return ("cmd.exe", $"/c \"{command}\"");
        return ("/bin/sh", $"-c \"{command.Replace("\"", "\\\"")}\"");
    }

    private static IEnumerable<(string k, string v)> ExtractEnv(Step step)
    {
        if (!step.Parameters.TryGetValue("env", out var env) || env is null) yield break;
        if (env is not System.Collections.IDictionary dict) yield break;
        foreach (System.Collections.DictionaryEntry e in dict)
            if (e.Key is string k && e.Value is string v)
                yield return (k, v);
    }
}
