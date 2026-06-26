using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Core.Execution;

/// <summary>执行层 - 单个 step 的执行器。只执行 step，不做任何决策。</summary>
public interface IStepExecutor
{
    /// <summary>该执行器是否能处理此 step（按 OperationType + Action 匹配）。</summary>
    bool CanHandle(Step step);

    /// <summary>执行 step 并返回结果。</summary>
    Task<StepResult> ExecuteAsync(Step step, StepExecutionContext ctx, CancellationToken ct = default);
}
