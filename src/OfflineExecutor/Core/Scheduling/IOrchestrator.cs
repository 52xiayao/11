using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Core.Scheduling;

/// <summary>
/// 调度层 - 编排器。负责 Task → Step 拆解、Operation Type 判定、Step 生成。
/// 只“安排怎么做”，不执行动作。
/// </summary>
public interface IOrchestrator
{
    /// <summary>将任务拆解为 step 并填入 <see cref="ExecutorTask.Steps"/>，返回步骤列表。</summary>
    Task<IReadOnlyList<Step>> PlanAsync(ExecutorTask task, CancellationToken ct = default);
}
