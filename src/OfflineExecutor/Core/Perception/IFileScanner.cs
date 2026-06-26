namespace OfflineExecutor.Core.Perception;

/// <summary>感知层 - 文件扫描。只负责采集文件系统信息，不做任何判断。</summary>
public interface IFileScanner
{
    /// <summary>采集指定路径信息，<paramref name="maxDepth"/> 控制目录递归深度。</summary>
    FileScanResult Scan(string path, int maxDepth = 0);
}
