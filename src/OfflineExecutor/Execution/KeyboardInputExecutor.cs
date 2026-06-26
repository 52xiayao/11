using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Execution;

/// <summary>
/// 执行层 - 键盘输入。只执行 step，不做任何决策。
/// 模拟模式（或无显示环境）下仅记录意图并返回成功；否则通过 xdotool type 真实输入。
/// </summary>
public sealed class KeyboardInputExecutor : IStepExecutor
{
    public bool CanHandle(Step step) =>
        step.OperationType == OperationType.Ui && step.Action.Equals("keyboard_type", StringComparison.OrdinalIgnoreCase);

    public async Task<StepResult> ExecuteAsync(Step step, StepExecutionContext ctx, CancellationToken ct = default)
    {
        var text = step.Get("text", string.Empty);
        var key = step.Get("key", string.Empty); // 例如 Return/Escape/ctrl+c

        if (ctx.SimulationMode || !MouseClickExecutor.HasDisplay())
        {
            if (!string.IsNullOrEmpty(text))
                ctx.Log.Info($"    [sim] keyboard_type text=\"{text}\"");
            if (!string.IsNullOrEmpty(key))
                ctx.Log.Info($"    [sim] keyboard_type key={key}");
            return StepResult.Ok("simulated keyboard input");
        }

        if (!string.IsNullOrEmpty(text))
        {
            // xdotool type --clearmodifiers -- "text"
            var escaped = text.Replace("\\", "\\\\").Replace("\"", "\\\"");
            return await MouseClickExecutor.RunXdotool($"type --clearmodifiers -- \"{escaped}\"", ctx, ct);
        }
        if (!string.IsNullOrEmpty(key))
        {
            return await MouseClickExecutor.RunXdotool($"key {key}", ctx, ct);
        }
        return StepResult.Fail("keyboard_type 需要 text 或 key 参数", retryable: false);
    }
}
