using System.Diagnostics;
using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Execution;

/// <summary>
/// 执行层 - 鼠标点击。只执行 step，不做任何决策。
/// 模拟模式（或无显示环境）下仅记录意图并返回成功；否则通过 xdotool 真实点击。
/// </summary>
public sealed class MouseClickExecutor : IStepExecutor
{
    public bool CanHandle(Step step) =>
        step.OperationType == OperationType.Ui && step.Action.Equals("mouse_click", StringComparison.OrdinalIgnoreCase);

    public async Task<StepResult> ExecuteAsync(Step step, StepExecutionContext ctx, CancellationToken ct = default)
    {
        var x = step.Get("x", 0);
        var y = step.Get("y", 0);
        var button = step.Get("button", "left"); // left/right/middle

        if (ctx.SimulationMode || !HasDisplay())
        {
            ctx.Log.Info($"    [sim] mouse_click button={button} at ({x},{y})");
            return StepResult.Ok($"simulated click {button}@({x},{y})");
        }

        return await RunXdotool($"mousemove {x} {y} && xdotool click {MapButton(button)}", ctx, ct);
    }

    private static int MapButton(string b) => b.ToLowerInvariant() switch
    {
        "left" => 1,
        "middle" => 2,
        "right" => 3,
        _ => 1,
    };

    internal static bool HasDisplay() => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"));

    internal static async Task<StepResult> RunXdotool(string args, StepExecutionContext ctx, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("/bin/sh", $"-c \"xdotool {args}\"")
        {
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return StepResult.Fail("无法启动 xdotool", retryable: true);
            await p.WaitForExitAsync(ct);
            if (p.ExitCode != 0)
            {
                var err = await p.StandardError.ReadToEndAsync(ct);
                return StepResult.Fail($"xdotool exit={p.ExitCode}: {err.Trim()}", retryable: true);
            }
            return StepResult.Ok("xdotool ok");
        }
        catch (Exception ex)
        {
            return StepResult.Fail($"xdotool 不可用：{ex.Message}", retryable: false);
        }
    }
}
