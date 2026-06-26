using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Scheduling;

/// <summary>失败重试策略。</summary>
public sealed class RetryPolicy
{
    /// <summary>最大尝试次数（含首次），默认 3。</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>重试基础延迟（毫秒），默认 200。</summary>
    public int BaseDelayMs { get; init; } = 200;

    /// <summary>是否指数退避，默认 true。</summary>
    public bool ExponentialBackoff { get; init; } = true;

    /// <summary>判定某次失败是否应重试。</summary>
    public bool ShouldRetry(StepResult result, int attempt) =>
        !result.Success && result.Retryable && attempt < MaxAttempts;

    /// <summary>计算第 <paramref name="attempt"/> 次重试前的等待毫秒数。</summary>
    public int DelayFor(int attempt)
    {
        if (!ExponentialBackoff) return BaseDelayMs;
        return BaseDelayMs * (int)Math.Pow(2, attempt - 1);
    }

    public static RetryPolicy Default => new();
    public static RetryPolicy NoRetry => new() { MaxAttempts = 1 };
}
