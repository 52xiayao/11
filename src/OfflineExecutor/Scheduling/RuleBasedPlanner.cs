using System.Text.Json;
using OfflineExecutor.Core;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Core.Scheduling;

namespace OfflineExecutor.Scheduling;

/// <summary>
/// 规则规划器（IAiPlanner 默认实现）。无需外部依赖，离线可用。
/// 优先级：
/// 1) task.Metadata["steps"] 为 JSON step 数组 → 直接反序列化；
/// 2) 否则把 task.Description 当作 DSL 解析（见 <see cref="TaskDsl"/>）。
/// </summary>
public sealed class RuleBasedPlanner : IAiPlanner
{
    private readonly ILog? _log;
    public RuleBasedPlanner(ILog? log = null) => _log = log;

    public Task<IReadOnlyList<Step>> PlanStepsAsync(ExecutorTask task, CancellationToken ct = default)
    {
        IReadOnlyList<Step> steps;

        if (task.Metadata.TryGetValue("steps", out var raw) && raw is JsonElement je && je.ValueKind == JsonValueKind.Array)
        {
            steps = je.Deserialize<List<Step>>(Core.Models.JsonOpts.Default) ?? new List<Step>();
            _log?.Debug($"RuleBasedPlanner: 从 Metadata[steps] 解析出 {steps.Count} 个 step。");
        }
        else if (!string.IsNullOrWhiteSpace(task.Description))
        {
            steps = TaskDsl.Parse(task.Id, task.Description);
            _log?.Debug($"RuleBasedPlanner: 从 Description DSL 解析出 {steps.Count} 个 step。");
        }
        else
        {
            steps = Array.Empty<Step>();
            _log?.Warn("RuleBasedPlanner: 任务无 steps 元数据且 Description 为空，产出 0 个 step。");
        }

        // 校验：每个 step 必须有 action
        foreach (var s in steps)
        {
            if (string.IsNullOrWhiteSpace(s.Action))
                throw new InvalidOperationException($"step {s.Id} 缺少 action");
        }

        return Task.FromResult(steps);
    }
}
