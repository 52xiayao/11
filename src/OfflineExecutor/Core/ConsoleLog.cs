namespace OfflineExecutor.Core;

/// <summary>控制台日志实现（带时间戳与级别前缀）。</summary>
public sealed class ConsoleLog : ILog
{
    public static readonly ConsoleLog Instance = new();

    public void Info(string message) => Write("INFO", message, ConsoleColor.Green);
    public void Warn(string message) => Write("WARN", message, ConsoleColor.Yellow);
    public void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}", ConsoleColor.Red);
    public void Debug(string message) => Write("DEBUG", message, ConsoleColor.DarkGray);

    private static void Write(string level, string message, ConsoleColor color)
    {
        var prev = Console.ForegroundColor;
        try
        {
            Console.ForegroundColor = color;
            Console.WriteLine($"{DateTime.UtcNow:HH:mm:ss.fff} [{level}] {message}");
        }
        finally
        {
            Console.ForegroundColor = prev;
        }
    }
}
