using System.Diagnostics;
using System.Text.Json;
using OfflineExecutor.Core;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Core.Scheduling;

namespace OfflineExecutor.Scheduling;

/// <summary>
/// Python AI 规划器（IAiPlanner 可选实现）。通过 stdin/stdout JSON 协议与外部 Python 脚本交互，
/// 把自然语言任务描述交给 AI 拆解为 step。
///
/// 协议：
///   stdin  -> {"task":{"id","name","description","metadata"}}
///   stdout <- [{"operationType":"ui|file|system|api","action":"...","parameters":{...}}, ...]
///
/// 若 python3 或脚本不存在，构造时即抛出明确异常——因此它是“可选”的：未配置时使用 RuleBasedPlanner。
/// </summary>
public sealed class PythonAiPlanner : IAiPlanner
{
    private readonly string _python;
    private readonly string _script;
    private readonly ILog? _log;

    public PythonAiPlanner(string scriptPath, string? pythonExecutable = null, ILog? log = null)
    {
        _script = scriptPath;
        _python = pythonExecutable ?? ResolvePython();
        _log = log;

        if (!File.Exists(_script))
            throw new FileNotFoundException($"PythonAiPlanner: 脚本不存在：{_script}", _script);
    }

    public async Task<IReadOnlyList<Step>> PlanStepsAsync(ExecutorTask task, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(new
        {
            task = new
            {
                id = task.Id,
                name = task.Name,
                description = task.Description,
                metadata = task.Metadata,
            },
        }, Core.Models.JsonOpts.Default);

        var psi = new ProcessStartInfo(_python, $"\"{_script}\"")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var p = Process.Start(psi)
            ?? throw new InvalidOperationException("无法启动 python 进程");

        await p.StandardInput.WriteLineAsync(payload);
        p.StandardInput.Close();

        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync(ct);

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (p.ExitCode != 0)
            throw new InvalidOperationException($"Python 规划器退出码 {p.ExitCode}：{stderr}");

        var steps = JsonSerializer.Deserialize<List<Step>>(stdout, Core.Models.JsonOpts.Default)
            ?? new List<Step>();

        // 补齐 TaskId / Order
        for (var i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            steps[i] = new Step
            {
                Id = s.Id,
                TaskId = task.Id,
                Order = i,
                OperationType = s.OperationType,
                Action = s.Action,
                Parameters = s.Parameters,
            };
        }

        _log?.Info($"PythonAiPlanner: AI 产出 {steps.Count} 个 step。");
        return steps;
    }

    private static string ResolvePython()
    {
        foreach (var candidate in new[] { "python3", "python" })
        {
            try
            {
                var psi = new ProcessStartInfo(candidate, "--version")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                };
                using var p = Process.Start(psi);
                if (p is not null && p.WaitForExit(2000) && p.ExitCode == 0) return candidate;
            }
            catch { /* 尝试下一个 */ }
        }
        throw new InvalidOperationException("未找到 python3/python 可执行文件，无法启用 PythonAiPlanner。");
    }
}
