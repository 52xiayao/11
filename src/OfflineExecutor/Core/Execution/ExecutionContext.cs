using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Core.Execution;

/// <summary>执行上下文：贯穿单次 step 执行的运行时信息。</summary>
public sealed class StepExecutionContext
{
    public string WorkingDirectory { get; init; } = Directory.GetCurrentDirectory();

    /// <summary>
    /// 模拟模式：UI 类执行器在无显示环境（headless CI）下不真正操作鼠标键盘，
    /// 仅记录意图并返回成功。文件 / 系统 / API 执行器不受此开关影响。
    /// </summary>
    public bool SimulationMode { get; init; }

    public ILog Log { get; init; } = NullLog.Instance;

    /// <summary>该任务已执行的步骤输出，供后续 step 引用（如前一步生成的文件路径）。</summary>
    public Dictionary<string, string> StepOutputs { get; } = new();

    public CancellationToken CancellationToken { get; init; }
}

/// <summary>默认空日志实现。</summary>
public sealed class NullLog : ILog
{
    public static readonly NullLog Instance = new();
    public void Info(string message) { }
    public void Warn(string message) { }
    public void Error(string message, Exception? ex = null) { }
    public void Debug(string message) { }
}
