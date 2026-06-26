namespace OfflineExecutor.Core.Perception;

/// <summary>屏幕快照。感知层只采集，不判断内容含义。</summary>
public sealed class ScreenSnapshot
{
    public int Width { get; init; }
    public int Height { get; init; }
    public DateTime CapturedAt { get; init; } = DateTime.UtcNow;

    /// <summary>若已落盘，保存路径；否则为 null。</summary>
    public string? FilePath { get; init; }

    /// <summary>原始像素数据（可选，采集失败或无显示时为 null）。</summary>
    public byte[]? Pixels { get; init; }

    public bool Available => Width > 0 && Height > 0;
}
