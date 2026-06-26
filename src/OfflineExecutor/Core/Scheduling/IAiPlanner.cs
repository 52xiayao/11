using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Core.Scheduling;

/// <summary>
/// AI 规划器钩子（可选）。默认实现为 <c>RuleBasedPlanner</c>，
/// 也可由外部 Python 进程实现（见 <c>PythonAiPlanner</c>，通过 stdin/stdout JSON 协议交互）。
/// </summary>
public interface IAiPlanner
{
    /// <summary>将高层任务拆解为有序 step 列表（不含执行结果）。</summary>
    Task<IReadOnlyList<Step>> PlanStepsAsync(ExecutorTask task, CancellationToken ct = default);
}
