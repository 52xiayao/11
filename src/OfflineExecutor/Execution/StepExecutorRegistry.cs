using OfflineExecutor.Core.Execution;

namespace OfflineExecutor.Execution;

/// <summary>执行器注册表：聚合所有执行器，提供默认执行器集合。</summary>
public sealed class StepExecutorRegistry
{
    private readonly List<IStepExecutor> _executors = new();

    public IReadOnlyList<IStepExecutor> Executors => _executors;

    public StepExecutorRegistry Register(IStepExecutor executor)
    {
        _executors.Add(executor);
        return this;
    }

    /// <summary>注册全部内置执行器（文件 / 系统 / API / 鼠标 / 键盘）。</summary>
    public static StepExecutorRegistry CreateDefault() => new StepExecutorRegistry()
        .Register(new FileOpsExecutor())
        .Register(new SystemCommandExecutor())
        .Register(new ApiCallExecutor())
        .Register(new MouseClickExecutor())
        .Register(new KeyboardInputExecutor());
}
