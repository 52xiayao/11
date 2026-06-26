using System.Collections.Concurrent;
using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Scheduling;

/// <summary>
/// 任务队列（调度层组件）。线程安全的内存队列，支持多生产者单消费者。
/// </summary>
public sealed class TaskQueue
{
    private readonly BlockingCollection<ExecutorTask> _queue = new();

    public void Enqueue(ExecutorTask task) => _queue.Add(task);

    public bool TryDequeue(out ExecutorTask task) => _queue.TryTake(out task!);

    public IEnumerable<ExecutorTask> GetConsumingEnumerable(CancellationToken ct) =>
        _queue.GetConsumingEnumerable(ct);

    public int Count => _queue.Count;

    public void CompleteAdding() => _queue.CompleteAdding();
}
