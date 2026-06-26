using OfflineExecutor.Core;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Core.Scheduling;

namespace OfflineExecutor.Scheduling;

/// <summary>
/// 调度层 - 编排器。委托 <see cref="IAiPlanner"/> 完成 Task → Step 拆解、Operation Type 判定、Step 生成，
/// 并把结果填入任务。只“安排怎么做”，不执行动作。
/// </summary>
public sealed class Orchestrator : IOrchestrator
{
    private readonly IAiPlanner _planner;
    private readonly ILog? _log;

    public Orchestrator(IAiPlanner planner, ILog? log = null)
    {
        _planner = planner;
        _log = log;
    }

    public async Task<IReadOnlyList<Step>> PlanAsync(ExecutorTask task, CancellationToken ct = default)
    {
        var steps = await _planner.PlanStepsAsync(task, ct);

        task.Steps.Clear();
        // 保证 TaskId / Order 正确（AI 产出可能缺失）
        for (var i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            task.Steps.Add(new Step
            {
                Id = s.Id,
                TaskId = task.Id,
                Order = i,
                OperationType = s.OperationType,
                Action = s.Action,
                Parameters = s.Parameters,
            });
        }

        _log?.Info($"Orchestrator: 任务 '{task.Name}' 拆解为 {task.Steps.Count} 个 step。");
        return task.Steps;
    }
}
