namespace OfflineExecutor.Core.Models;

/// <summary>任务级状态机（避开 System.Threading.Tasks.TaskStatus 同名冲突）。</summary>
public enum ExecutorTaskStatus
{
    Pending,
    Running,
    Succeeded,
    Failed,
    Cancelled,
}
