namespace OfflineExecutor.Core.Models;

/// <summary>步骤级状态机。</summary>
public enum StepStatus
{
    Pending,
    Running,
    Succeeded,
    Failed,
    Skipped,
}
