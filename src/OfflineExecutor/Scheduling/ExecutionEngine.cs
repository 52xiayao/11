using System.Diagnostics;
using OfflineExecutor.Core;
using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Core.Scheduling;

namespace OfflineExecutor.Scheduling;

/// <summary>
/// 调度层 - 执行引擎。整合 Queue（任务队列）/ State（状态机）/ Retry（失败重试）/ Snapshot（状态快照）。
/// 只“安排怎么做”：依次把 step 委托给执行层的 <see cref="IStepExecutor"/>，自身不执行任何动作。
/// </summary>
public sealed class ExecutionEngine : IExecutionEngine
{
    private readonly IReadOnlyList<IStepExecutor> _executors;
    private readonly RetryPolicy _retry;
    private readonly ILog _log;
    private readonly bool _simulationMode;

    public ExecutionEngine(
        IEnumerable<IStepExecutor> executors,
        RetryPolicy? retry = null,
        ILog? log = null,
        bool simulationMode = false)
    {
        _executors = executors.ToList();
        _retry = retry ?? RetryPolicy.Default;
        _log = log ?? NullLog.Instance;
        _simulationMode = simulationMode;
    }

    public bool SimulationMode => _simulationMode;

    /// <summary>step 开始执行时触发（UI/observability 用）。可选。</summary>
    public Action<ExecutorTask, Step>? OnStepStarted { get; set; }

    /// <summary>step 执行结束（含重试）时触发。可选。</summary>
    public Action<ExecutorTask, Step>? OnStepFinished { get; set; }

    /// <summary>任务结束（成功/失败）时触发。可选。</summary>
    public Action<ExecutorTask>? OnTaskFinished { get; set; }

    public async Task<ExecutorTask> RunAsync(ExecutorTask task, CancellationToken ct = default)
    {
        task.Status = ExecutorTaskStatus.Running;
        task.StartedAt = DateTime.UtcNow;
        task.FailureReason = null;
        _log.Info($"Engine: 开始执行任务 '{task.Name}'（{task.Steps.Count} step）{(SimulationMode ? " [simulation]" : "")}");

        var ctx = new StepExecutionContext
        {
            WorkingDirectory = Directory.GetCurrentDirectory(),
            SimulationMode = _simulationMode,
            Log = _log,
            CancellationToken = ct,
        };

        foreach (var step in task.Steps)
        {
            ct.ThrowIfCancellationRequested();

            var executor = FindExecutor(step);
            if (executor is null)
            {
                var msg = $"无执行器可处理 step：{step.OperationType}/{step.Action}";
                step.Status = StepStatus.Failed;
                step.Result = StepResult.Fail(msg, retryable: false);
                OnStepFinished?.Invoke(task, step);
                FailTask(task, msg);
                OnTaskFinished?.Invoke(task);
                return task;
            }

            step.Status = StepStatus.Running;
            _log.Info($"  → step#{step.Order} {step.OperationType}/{step.Action}");
            OnStepStarted?.Invoke(task, step);

            var attempt = 0;
            StepResult result;
            while (true)
            {
                attempt++;
                step.AttemptCount = attempt;
                var sw = Stopwatch.StartNew();
                try
                {
                    result = await executor.ExecuteAsync(step, ctx, ct);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    result = StepResult.Fail($"{ex.GetType().Name}: {ex.Message}", retryable: true, sw.ElapsedMilliseconds);
                }
                sw.Stop();
                result = result with { DurationMs = result.DurationMs == 0 ? sw.ElapsedMilliseconds : result.DurationMs };
                step.Result = result;

                if (result.Success)
                {
                    step.Status = StepStatus.Succeeded;
                    if (!string.IsNullOrEmpty(result.Output))
                        ctx.StepOutputs[step.Id] = result.Output;
                    _log.Info($"    ✓ {result}（尝试 {attempt}）");
                    OnStepFinished?.Invoke(task, step);
                    break;
                }

                if (_retry.ShouldRetry(result, attempt))
                {
                    _log.Warn($"    ✗ {result}（尝试 {attempt}），将在 {_retry.DelayFor(attempt)}ms 后重试");
                    await Task.Delay(_retry.DelayFor(attempt), ct);
                    continue;
                }

                step.Status = StepStatus.Failed;
                FailTask(task, $"step#{step.Order} {step.OperationType}/{step.Action} 失败：{result.Error}");
                _log.Error($"    ✗ {result}（尝试 {attempt}，已耗尽重试）");
                OnStepFinished?.Invoke(task, step);
                OnTaskFinished?.Invoke(task);
                return task;
            }
        }

        task.Status = ExecutorTaskStatus.Succeeded;
        task.FinishedAt = DateTime.UtcNow;
        _log.Info($"Engine: 任务 '{task.Name}' 成功完成。");
        OnTaskFinished?.Invoke(task);
        return task;
    }

    /// <summary>从队列持续消费并执行任务，直到队列完成添加且为空，或被取消。</summary>
    public async Task RunQueueAsync(TaskQueue queue, CancellationToken ct = default)
    {
        foreach (var task in queue.GetConsumingEnumerable(ct))
        {
            await RunAsync(task, ct);
        }
    }

    public TaskSnapshot Snapshot(ExecutorTask task) => new()
    {
        TaskId = task.Id,
        TaskName = task.Name,
        TaskStatus = task.Status,
        Steps = task.Steps.Select(s => s.Clone()).ToArray(),
        FailureReason = task.FailureReason,
    };

    private IStepExecutor? FindExecutor(Step step)
    {
        foreach (var ex in _executors)
            if (ex.CanHandle(step)) return ex;
        return null;
    }

    private static void FailTask(ExecutorTask task, string reason)
    {
        task.Status = ExecutorTaskStatus.Failed;
        task.FinishedAt = DateTime.UtcNow;
        task.FailureReason = reason;
    }
}
