using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Core.Scheduling;

/// <summary>
/// 调度层 - 执行引擎。负责 Queue（任务队列）/ State（状态机）/ Retry（失败重试）/ Snapshot（状态快照）。
/// 只“安排怎么做”，不直接执行动作（动作委托给执行层的 <see cref="Execution.IStepExecutor"/>）。
/// </summary>
public interface IExecutionEngine
{
    /// <summary>运行任务：依次执行其 steps，处理状态流转、重试与快照。</summary>
    Task<ExecutorTask> RunAsync(ExecutorTask task, CancellationToken ct = default);

    /// <summary>对当前任务状态生成快照。</summary>
    TaskSnapshot Snapshot(ExecutorTask task);
}
