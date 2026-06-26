namespace OfflineExecutor.Core.Perception;

/// <summary>文件系统采集结果。</summary>
public sealed class FileScanResult
{
    public string Path { get; init; } = string.Empty;
    public bool Exists { get; init; }
    public bool IsDirectory { get; init; }
    public long SizeBytes { get; init; }
    public DateTime? ModifiedAt { get; init; }
    public IReadOnlyList<FileScanResult> Children { get; init; } = Array.Empty<FileScanResult>();
}
