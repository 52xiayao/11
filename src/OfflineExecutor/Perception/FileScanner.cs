using OfflineExecutor.Core.Perception;

namespace OfflineExecutor.Perception;

/// <summary>文件扫描器。只采集文件系统信息，不做任何判断。</summary>
public sealed class FileScanner : IFileScanner
{
    public FileScanResult Scan(string path, int maxDepth = 0) => ScanInternal(path, maxDepth, depth: 0);

    private static FileScanResult ScanInternal(string path, int maxDepth, int depth)
    {
        var exists = File.Exists(path) || Directory.Exists(path);
        if (!exists)
        {
            return new FileScanResult { Path = path, Exists = false };
        }

        var isDir = Directory.Exists(path);
        var info = isDir ? null : new FileInfo(path);
        var dirInfo = isDir ? new DirectoryInfo(path) : null;

        var children = Array.Empty<FileScanResult>();
        if (isDir && depth < maxDepth)
        {
            var list = new List<FileScanResult>();
            try
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(path))
                {
                    list.Add(ScanInternal(entry, maxDepth, depth + 1));
                }
            }
            catch { /* 权限不足等：返回已采集部分 */ }
            children = list.ToArray();
        }

        return new FileScanResult
        {
            Path = path,
            Exists = true,
            IsDirectory = isDir,
            SizeBytes = info?.Length ?? 0,
            ModifiedAt = info?.LastWriteTimeUtc ?? dirInfo?.LastWriteTimeUtc,
            Children = children,
        };
    }
}
