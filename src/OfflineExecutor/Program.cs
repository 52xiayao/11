using System.Net;
using System.Text;
using OfflineExecutor.Core;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Core.Scheduling;
using OfflineExecutor.Execution;
using OfflineExecutor.Perception;
using OfflineExecutor.Photino;
using OfflineExecutor.Scheduling;

namespace OfflineExecutor;

/// <summary>
/// 离线执行器入口。
/// - <c>ui</c>（默认）：启动桌面 GUI 控制台（Photino，单进程 WebView，完全离线无服务器）。
/// - <c>demo</c>：跑端到端 CLI demo（感知 → 调度 → 执行）。
/// </summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var mode = args.Length == 0 ? "ui" : args[0].ToLowerInvariant();
        return mode switch
        {
            "demo" => await RunDemoAsync(),
            "ui" or "gui" or "console" => RunUi(),
            _ => RunUi(),
        };
    }

    private static int RunUi()
    {
        var log = ConsoleLog.Instance;
        log.Info("=== OfflineExecutor · 桌面控制台（离线） ===");
        log.Info($"工作目录: {Directory.GetCurrentDirectory()}");

        var app = new PhotinoApp();
        try { app.Run(); }
        catch (Exception ex) { log.Error("GUI 异常退出", ex); return 1; }
        return 0;
    }

    private static async Task<int> RunDemoAsync()
    {
        var log = ConsoleLog.Instance;
        log.Info("=== 离线执行器 OfflineExecutor (demo) ===");
        log.Info($"工作目录: {Directory.GetCurrentDirectory()}");
        log.Info($"运行模式: {(MouseClickExecutor.HasDisplay() ? "有显示" : "headless(UI 将模拟)")}");
        Console.WriteLine();

        // ── 感知层：只采集，不判断 ──────────────────────────────
        log.Info("── 感知层 ──");
        var fileScanner = new FileScanner();
        var scan = fileScanner.Scan(Directory.GetCurrentDirectory(), maxDepth: 1);
        log.Info($"文件扫描: {scan.Path} 存在={scan.Exists} 目录={scan.IsDirectory} 子项={scan.Children.Count}");

        var screenScanner = new ScreenScanner(log);
        var shot = screenScanner.Capture();
        log.Info($"屏幕扫描: 可用={shot.Available} {shot.Width}x{shot.Height}");
        Console.WriteLine();

        // ── 启动本地 HTTP 服务，供 API 执行器调用（保证离线可跑） ──
        using var server = new LocalEchoServer("http://localhost:18080/");
        server.Start();
        log.Info($"本地 API 服务: {server.Url}");
        Console.WriteLine();

        // ── 调度层 + 执行层 装配 ─────────────────────────────────
        var registry = StepExecutorRegistry.CreateDefault();
        var planner = new RuleBasedPlanner(log);
        var orchestrator = new Orchestrator(planner, log);
        var engine = new ExecutionEngine(
            registry.Executors,
            retry: new RetryPolicy { MaxAttempts = 2, BaseDelayMs = 100 },
            log: log,
            simulationMode: !MouseClickExecutor.HasDisplay());

        // ── 定义任务（DSL） ─────────────────────────────────────
        var task = new ExecutorTask
        {
            Name = "demo-end-to-end",
            Description = $@"
# 1) 文件操作：写入
file:write path=out/demo.txt content=""Hello from OfflineExecutor""
# 2) 文件操作：追加一行
file:append path=out/demo.txt content="" - second line appended""
# 3) 文件操作：读回内容
file:read path=out/demo.txt
# 4) 系统命令：统计行数
system:run command=""wc -l < out/demo.txt""
# 5) API 调用：GET 本地服务
api:get url=""{server.Url}echo?msg=hi"" timeoutMs=5000
# 6) UI 自动化：鼠标点击（headless 下模拟）
ui:mouse_click x=120 y=80 button=left
# 7) UI 自动化：键盘输入（headless 下模拟）
ui:keyboard_type text=""automated-typing""
",
        };

        // ── 调度层：Task → Step 拆解 ────────────────────────────
        log.Info("── 调度层：Orchestrator 拆解 ──");
        var steps = await orchestrator.PlanAsync(task);
        foreach (var s in steps)
            log.Info($"  step#{s.Order} {s.OperationType}/{s.Action} 参数={FormatParams(s)}");
        Console.WriteLine();

        // ── 执行层：依次执行 step ───────────────────────────────
        log.Info("── 执行层：ExecutionEngine 运行 ──");
        await engine.RunAsync(task);
        Console.WriteLine();

        // ── 快照 ───────────────────────────────────────────────
        var snap = engine.Snapshot(task);
        log.Info("── 任务快照 ──");
        log.Info($"任务: {snap.TaskName} 状态: {snap.TaskStatus}");
        foreach (var s in snap.Steps)
            log.Info($"  step#{s.Order} {s.OperationType}/{s.Action} -> {s.Status} 尝试={s.AttemptCount} {(s.Result is null ? "" : s.Result.ToString())}");
        Console.WriteLine();

        log.Info($"最终: {task.Status}{(task.FailureReason is null ? "" : $" 原因={task.FailureReason}")}");

        // ── 可选：Python AI 规划器演示（脚本/python3 不存在则跳过） ──
        await RunPythonPlannedDemoAsync(engine, log);

        server.Stop();
        return task.Status == ExecutorTaskStatus.Succeeded ? 0 : 1;
    }

    /// <summary>若 tools/ai_planner.py 与 python3 可用，则用 PythonAiPlanner 规划并执行第二个任务。</summary>
    private static async Task RunPythonPlannedDemoAsync(ExecutionEngine engine, ILog log)
    {
        var script = Path.Combine(Directory.GetCurrentDirectory(), "tools", "ai_planner.py");
        if (!File.Exists(script))
        {
            log.Info($"（未发现 {script}，跳过 Python AI 规划器演示）");
            return;
        }

        Console.WriteLine();
        log.Info("── 可选：Python AI 规划器 ──");
        IAiPlanner pyPlanner;
        try
        {
            pyPlanner = new PythonAiPlanner(script, log: log);
        }
        catch (Exception ex)
        {
            log.Warn($"Python AI 规划器不可用，跳过：{ex.Message}");
            return;
        }

        var pyOrchestrator = new Orchestrator(pyPlanner, log);
        var pyTask = new ExecutorTask
        {
            Name = "demo-python-ai",
            Description = "greet the user, list files and ping the api",
        };
        try
        {
            await pyOrchestrator.PlanAsync(pyTask);
            await engine.RunAsync(pyTask);
            var snap = engine.Snapshot(pyTask);
            log.Info($"Python 规划任务状态: {snap.TaskStatus}（{snap.Steps.Count} step）");
        }
        catch (Exception ex)
        {
            log.Error("Python AI 规划器演示失败", ex);
        }
    }

    private static string FormatParams(Step s)
    {
        if (s.Parameters.Count == 0) return "(none)";
        var parts = new List<string>();
        foreach (var (k, v) in s.Parameters)
        {
            var vs = v?.ToString() ?? "null";
            if (vs.Length > 40) vs = vs[..40] + "…";
            parts.Add($"{k}={vs}");
        }
        return string.Join(", ", parts);
    }
}
