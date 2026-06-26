using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Core.Scheduling;

/// <summary>任务状态快照，用于持久化 / 恢复 / 可观测。</summary>
public sealed class TaskSnapshot
{
    public string TaskId { get; init; } = string.Empty;
    public string TaskName { get; init; } = string.Empty;
    public ExecutorTaskStatus TaskStatus { get; init; }
    public DateTime TakenAt { get; init; } = DateTime.UtcNow;
    public IReadOnlyList<Step> Steps { get; init; } = Array.Empty<Step>();
    public string? FailureReason { get; init; }
}
