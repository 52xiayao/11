using System.Collections.Concurrent;
using System.Text.Json;
using System.Web;
using OfflineExecutor.Core;
using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Core.Scheduling;
using OfflineExecutor.Execution;
using OfflineExecutor.Scheduling;
using PhotinoNET;

namespace OfflineExecutor.Photino;

/// <summary>
/// 桌面 GUI 控制台（Photino 单进程 WebView）。完全离线，无 HTTP 服务器。
///
/// JS↔C# 交互协议：
/// - JS → C#：window.Photino.postMessage(JSON.stringify({op:"run", command:"..."}))
///   op ∈ run(提交命令) | ready(前端就绪)
/// - C# → JS：window.SendWebMessage(JSON) → window.Photino.receiveMessage(json)
///   event ∈ hello / log / task_planned / step / task_done
/// </summary>
public sealed class PhotinoApp
{
    private readonly PhotinoWindow _window;
    private readonly Orchestrator _orchestrator;
    private readonly ExecutionEngine _engine;
    private readonly BlockingCollection<ExecutorTask> _queue = new();
    private readonly ConcurrentDictionary<string, string> _taskCmds = new();
    private readonly ChannelUiLog _log;
    private readonly Queue<string> _pending = new(); // 前端就绪前的消息缓冲
    private readonly bool _hasDisplay;
    private volatile bool _frontReady;

    public PhotinoApp()
    {
        _log = new ChannelUiLog(this);
        _hasDisplay = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"));

        var registry = StepExecutorRegistry.CreateDefault();
        _engine = new ExecutionEngine(
            registry.Executors,
            retry: new RetryPolicy { MaxAttempts = 2, BaseDelayMs = 150 },
            log: _log,
            simulationMode: !_hasDisplay);

        _engine.OnStepStarted = (t, s) => EmitStep(t, s);
        _engine.OnStepFinished = (t, s) => EmitStep(t, s);
        _engine.OnTaskFinished = t => EmitTaskDone(t);

        _orchestrator = new Orchestrator(new RuleBasedPlanner(_log), _log);

        _window = new PhotinoWindow()
            .SetTitle("OfflineExecutor 控制台")
            .SetUseOsDefaultSize(false)
            .SetSize(1200, 760)
            .Center();
    }

    public void Run()
    {
        var htmlPath = Path.Combine(AppContext.BaseDirectory, "Photino", "index.html");
        var uri = new Uri(htmlPath).AbsoluteUri;

        _window.RegisterWebMessageReceivedHandler((s, msg) => OnMessage(msg?.ToString() ?? ""));

        // 启动后台任务消费循环
        _ = Task.Run(ConsumeLoop);

        _log.Info("OfflineExecutor 控制台已启动（离线模式）");
        if (!_hasDisplay) _log.Warn("未检测到 DISPLAY，UI 执行器将走模拟模式");

        _window.Load(uri);
        _window.WaitForClose();

        _queue.CompleteAdding();
    }

    // ── 收到前端消息 ──────────────────────────────────────
    private void OnMessage(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var op = doc.RootElement.GetProperty("op").GetString();
            switch (op)
            {
                case "ready":
                    _frontReady = true;
                    SendToBrowser(new
                    {
                        @event = "hello",
                        simulationMode = _engine.SimulationMode,
                        hasDisplay = _hasDisplay,
                    });
                    // 切到前台后再启动 LocalEchoServer，供 api: 演示
                    EnsureEchoServer();
                    DrainPending();
                    break;
                case "run":
                    var cmd = doc.RootElement.GetProperty("command").GetString() ?? "";
                    SubmitCommand(cmd);
                    break;
            }
        }
        catch (Exception ex)
        {
            _log.Error("解析前端消息失败", ex);
        }
    }

    private void DrainPending()
    {
        lock (_pending)
        {
            while (_pending.Count > 0)
            {
                var json = _pending.Dequeue();
                try { _window?.SendWebMessage(json); } catch { /* 窗口已关闭 */ }
            }
        }
    }

    private void SubmitCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            _log.Warn("空命令已忽略");
            return;
        }
        var task = new ExecutorTask
        {
            Name = "cmd-" + DateTime.UtcNow.ToString("HHmmss"),
            Description = command,
        };
        _taskCmds[task.Id] = command;
        _queue.Add(task);
        _log.Info($"已接受任务 {task.Id}：{Truncate(command, 80)}");
    }

    // ── 后台消费执行 ─────────────────────────────────────
    private async Task ConsumeLoop()
    {
        foreach (var task in _queue.GetConsumingEnumerable())
        {
            try
            {
                await _orchestrator.PlanAsync(task);
                SendToBrowser(new
                {
                    @event = "task_planned",
                    taskId = task.Id,
                    command = _taskCmds.GetValueOrDefault(task.Id),
                    stepCount = task.Steps.Count,
                    steps = task.Steps.Select(SerializeStep),
                });
                await _engine.RunAsync(task);
            }
            catch (Exception ex)
            {
                _log.Error($"任务 {task.Id} 异常", ex);
                task.Status = ExecutorTaskStatus.Failed;
                task.FailureReason = ex.Message;
                EmitTaskDone(task);
            }
        }
    }

    // ── 推送事件到前端 ────────────────────────────────────
    internal void SendToBrowser(object payload)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload, JsonOpts.Default);
            // Photino: C# → JS via SendWebMessage；前端用 window.Photino.receiveMessage 监听
            if (!_frontReady)
            {
                lock (_pending) _pending.Enqueue(json);
                return;
            }
            _window?.SendWebMessage(json);
        }
        catch { /* 窗口已关闭 */ }
    }

    private LocalEchoServer? _echo;
    private void EnsureEchoServer()
    {
        if (_echo is not null) return;
        try
        {
            _echo = new LocalEchoServer("http://localhost:18080/");
            _echo.Start();
            _log.Info($"本地回声 API 已启动：{_echo.Url}（供 api: 演示）");
        }
        catch (Exception ex)
        {
            _log.Warn($"本地回声 API 启动失败（api: 演示将不可用）：{ex.Message}");
        }
    }

    private void EmitStep(ExecutorTask task, Step step)
    {
        var meta = $"{task.Steps.Count(s => s.Status == StepStatus.Succeeded)}/{task.Steps.Count} 完成";
        SendToBrowser(new
        {
            @event = "step",
            taskId = task.Id,
            step = SerializeStep(step),
            taskMeta = meta,
        });
    }

    private void EmitTaskDone(ExecutorTask task)
    {
        var dur = task.StartedAt is { } s && task.FinishedAt is { } f
            ? (long)(f - s).TotalMilliseconds : (long?)null;
        SendToBrowser(new
        {
            @event = "task_done",
            taskId = task.Id,
            status = task.Status == ExecutorTaskStatus.Succeeded ? "succeeded" : "failed",
            failureReason = task.FailureReason,
            durationMs = dur,
        });
    }

    internal void EmitLog(string level, string message)
    {
        SendToBrowser(new
        {
            @event = "log",
            level,
            message,
            time = DateTime.UtcNow.ToString("HH:mm:ss.fff"),
        });
    }

    private static object SerializeStep(Step s) => new
    {
        id = s.Id,
        order = s.Order,
        type = s.OperationType.ToString().ToLower(),
        action = s.Action,
        status = s.Status.ToString().ToLower(),
        attempt = s.AttemptCount,
        result = s.Result is null ? null : new
        {
            success = s.Result.Success,
            output = s.Result.Output,
            error = s.Result.Error,
            durationMs = s.Result.DurationMs,
        },
    };

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}

/// <summary>ILog 实现：把日志同时写控制台并推到浏览器。</summary>
internal sealed class ChannelUiLog : ILog
{
    private readonly PhotinoApp _app;
    public ChannelUiLog(PhotinoApp app) => _app = app;

    public void Info(string message) { ConsoleLog.Instance.Info(message); _app.EmitLog("INFO", message); }
    public void Warn(string message) { ConsoleLog.Instance.Warn(message); _app.EmitLog("WARN", message); }
    public void Error(string message, Exception? ex = null)
    {
        var m = ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}";
        ConsoleLog.Instance.Error(message, ex);
        _app.EmitLog("ERROR", m);
    }
    public void Debug(string message) { ConsoleLog.Instance.Debug(message); _app.EmitLog("DEBUG", message); }
}

internal static class JsonOpts
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
}
