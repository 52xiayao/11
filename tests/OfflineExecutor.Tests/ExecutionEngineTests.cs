using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Scheduling;

namespace OfflineExecutor.Tests;

/// <summary>可控的假执行器：按预设脚本返回结果，用于测试调度层状态机/重试。</summary>
internal sealed class FakeStepExecutor : IStepExecutor
{
    private readonly Queue<StepResult> _results = new();
    public int Invocations { get; private set; }
    public string HandledAction { get; }

    public FakeStepExecutor(string action, params StepResult[] results)
    {
        HandledAction = action;
        foreach (var r in results) _results.Enqueue(r);
    }

    public bool CanHandle(Step step) => step.Action == HandledAction;

    public Task<StepResult> ExecuteAsync(Step step, StepExecutionContext ctx, CancellationToken ct = default)
    {
        Invocations++;
        var r = _results.Count > 0 ? _results.Dequeue() : StepResult.Ok();
        return Task.FromResult(r);
    }
}

public class ExecutionEngineTests
{
    private static Step Step(string action) => new()
    {
        Action = action,
        OperationType = OperationType.System,
        Order = 0,
    };

    [Fact]
    public async Task RunAsync_AllSucceed_TaskSucceeded()
    {
        var task = new ExecutorTask { Name = "t" };
        task.Steps.Add(Step("a"));
        var exec = new FakeStepExecutor("a", StepResult.Ok("done"));
        var engine = new ExecutionEngine(new[] { exec }, retry: RetryPolicy.NoRetry);

        await engine.RunAsync(task);

        Assert.Equal(ExecutorTaskStatus.Succeeded, task.Status);
        Assert.Equal(StepStatus.Succeeded, task.Steps[0].Status);
        Assert.NotNull(task.FinishedAt);
    }

    [Fact]
    public async Task RunAsync_NonRetryableFailure_TaskFailedStops()
    {
        var task = new ExecutorTask { Name = "t" };
        task.Steps.Add(Step("a"));
        task.Steps.Add(Step("b"));
        var execA = new FakeStepExecutor("a", StepResult.Fail("boom", retryable: false));
        var execB = new FakeStepExecutor("b", StepResult.Ok());
        var engine = new ExecutionEngine(new IStepExecutor[] { execA, execB }, retry: RetryPolicy.NoRetry);

        await engine.RunAsync(task);

        Assert.Equal(ExecutorTaskStatus.Failed, task.Status);
        Assert.Equal(StepStatus.Failed, task.Steps[0].Status);
        Assert.Equal(StepStatus.Pending, task.Steps[1].Status); // 未执行
        Assert.Equal(0, execB.Invocations);
        Assert.Contains("boom", task.FailureReason);
    }

    [Fact]
    public async Task RunAsync_RetryableFailureThenSuccess_TaskSucceeded()
    {
        var task = new ExecutorTask { Name = "t" };
        task.Steps.Add(Step("a"));
        var exec = new FakeStepExecutor("a",
            StepResult.Fail("transient", retryable: true),
            StepResult.Ok("recovered"));
        var engine = new ExecutionEngine(new[] { exec },
            retry: new RetryPolicy { MaxAttempts = 3, BaseDelayMs = 1 });

        await engine.RunAsync(task);

        Assert.Equal(ExecutorTaskStatus.Succeeded, task.Status);
        Assert.Equal(2, task.Steps[0].AttemptCount);
        Assert.Equal(2, exec.Invocations);
    }

    [Fact]
    public async Task RunAsync_RetryExhausted_TaskFailed()
    {
        var task = new ExecutorTask { Name = "t" };
        task.Steps.Add(Step("a"));
        var exec = new FakeStepExecutor("a",
            StepResult.Fail("always", retryable: true),
            StepResult.Fail("always", retryable: true),
            StepResult.Fail("always", retryable: true));
        var engine = new ExecutionEngine(new[] { exec },
            retry: new RetryPolicy { MaxAttempts = 3, BaseDelayMs = 1 });

        await engine.RunAsync(task);

        Assert.Equal(ExecutorTaskStatus.Failed, task.Status);
        Assert.Equal(3, task.Steps[0].AttemptCount);
    }

    [Fact]
    public async Task RunAsync_NoExecutorForStep_TaskFailed()
    {
        var task = new ExecutorTask { Name = "t" };
        task.Steps.Add(Step("nobody-handles-me"));
        var engine = new ExecutionEngine(Array.Empty<IStepExecutor>(), retry: RetryPolicy.NoRetry);

        await engine.RunAsync(task);

        Assert.Equal(ExecutorTaskStatus.Failed, task.Status);
        Assert.False(task.Steps[0].Result!.Retryable);
    }

    [Fact]
    public async Task Snapshot_ReflectsCurrentState()
    {
        var task = new ExecutorTask { Name = "t" };
        task.Steps.Add(Step("a"));
        var exec = new FakeStepExecutor("a", StepResult.Ok("out"));
        var engine = new ExecutionEngine(new[] { exec }, retry: RetryPolicy.NoRetry);

        await engine.RunAsync(task);
        var snap = engine.Snapshot(task);

        Assert.Equal(task.Id, snap.TaskId);
        Assert.Equal(ExecutorTaskStatus.Succeeded, snap.TaskStatus);
        Assert.Single(snap.Steps);
        Assert.Equal(StepStatus.Succeeded, snap.Steps[0].Status);
        // 快照应与原 step 解耦（克隆）
        Assert.NotSame(task.Steps[0], snap.Steps[0]);
    }
}
