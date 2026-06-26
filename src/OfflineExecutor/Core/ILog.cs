namespace OfflineExecutor.Core;

/// <summary>极简日志抽象，避免引入额外 NuGet 依赖，保证离线可构建。</summary>
public interface ILog
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
    void Debug(string message);
}
