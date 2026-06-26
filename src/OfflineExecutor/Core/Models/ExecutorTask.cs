namespace OfflineExecutor.Core.Models;

/// <summary>
/// 高层任务。进入调度层时通常只有 Name/Description，由 Orchestrator 拆解出 <see cref="Steps"/>。
/// </summary>
public sealed class ExecutorTask
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public ExecutorTaskStatus Status { get; set; } = ExecutorTaskStatus.Pending;

    public List<Step> Steps { get; } = new();

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    public DateTime? StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    /// <summary>自由元数据：感知层采集结果、外部传入的上下文等。</summary>
    public Dictionary<string, object?> Metadata { get; } = new();

    public string? FailureReason { get; set; }
}
