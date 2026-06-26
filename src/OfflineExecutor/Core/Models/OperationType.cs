namespace OfflineExecutor.Core.Models;

/// <summary>操作类型：调度层据此把 step 路由到对应执行器。</summary>
public enum OperationType
{
    /// <summary>UI 自动化：鼠标点击 / 键盘输入 / 界面元素操作。</summary>
    Ui,

    /// <summary>文件操作：读写 / 移动 / 删除等本地文件系统操作。</summary>
    File,

    /// <summary>系统命令：执行 shell 命令、进程管理。</summary>
    System,

    /// <summary>API 调用：HTTP / RPC 等外部接口调用。</summary>
    Api,
}
