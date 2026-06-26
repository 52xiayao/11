namespace OfflineExecutor.Core.Models;

/// <summary>单个 step 的执行结果。执行层产出，调度层消费（用于重试 / 快照）。</summary>
public sealed record StepResult
{
    public bool Success { get; init; }

    /// <summary>执行器返回的可读输出（命令 stdout / 接口响应体 / 文件路径等）。</summary>
    public string? Output { get; init; }

    /// <summary>失败时的错误信息。</summary>
    public string? Error { get; init; }

    public long DurationMs { get; init; }

    /// <summary>是否建议重试（执行器可标记不可重试的致命错误）。</summary>
    public bool Retryable { get; init; } = true;

    public static StepResult Ok(string? output = null, long durationMs = 0) =>
        new() { Success = true, Output = output, DurationMs = durationMs };

    public static StepResult Fail(string error, bool retryable = true, long durationMs = 0) =>
        new() { Success = false, Error = error, Retryable = retryable, DurationMs = durationMs };

    public override string ToString() =>
        Success ? $"OK ({DurationMs}ms)" : $"FAIL [{Error}] ({DurationMs}ms)";
}
