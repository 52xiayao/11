namespace OfflineExecutor.Core.Perception;

/// <summary>感知层 - 屏幕扫描。只负责采集屏幕信息，不做任何判断。</summary>
public interface IScreenScanner
{
    /// <summary>采集当前屏幕快照。</summary>
    /// <param name="saveToDir">若提供，将快照保存到该目录并返回 <see cref="ScreenSnapshot.FilePath"/>。</param>
    ScreenSnapshot Capture(string? saveToDir = null);
}
