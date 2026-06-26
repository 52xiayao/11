using System.Diagnostics;
using OfflineExecutor.Core;
using OfflineExecutor.Core.Perception;

namespace OfflineExecutor.Perception;

/// <summary>
/// 屏幕扫描器。只采集屏幕快照，不做任何判断。
/// 在无显示环境（headless CI）下优雅降级：返回 <see cref="ScreenSnapshot.Available"/>=false。
/// 有显示时优先调用系统截图工具（import/scrot）落盘。
/// </summary>
public sealed class ScreenScanner : IScreenScanner
{
    private readonly ILog? _log;

    public ScreenScanner(ILog? log = null) => _log = log;

    public ScreenSnapshot Capture(string? saveToDir = null)
    {
        var display = Environment.GetEnvironmentVariable("DISPLAY");
        if (string.IsNullOrWhiteSpace(display))
        {
            _log?.Debug("ScreenScanner: DISPLAY 未设置，无屏幕可采集。");
            return new ScreenSnapshot { Width = 0, Height = 0 };
        }

        var (w, h) = TryGetResolution();
        string? savedPath = null;
        if (!string.IsNullOrEmpty(saveToDir))
        {
            Directory.CreateDirectory(saveToDir);
            savedPath = TryCaptureToFile(saveToDir);
        }

        return new ScreenSnapshot
        {
            Width = w,
            Height = h,
            FilePath = savedPath,
        };
    }

    private static (int w, int h) TryGetResolution()
    {
        try
        {
            var psi = new ProcessStartInfo("xrandr", "--current")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };
            using var p = Process.Start(psi);
            if (p is null) return (0, 0);
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(1500);
            // 形如 "   1920x1080     60.00*+ ..."
            foreach (var line in output.Split('\n'))
            {
                var trimmed = line.Trim();
                var star = trimmed.IndexOf('*');
                if (star < 0) continue;
                var space = trimmed.IndexOf(' ');
                if (space <= 0) continue;
                var res = trimmed[..space];
                var parts = res.Split('x');
                if (parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h))
                    return (w, h);
            }
        }
        catch { /* 降级 */ }
        return (0, 0);
    }

    private static string? TryCaptureToFile(string dir)
    {
        foreach (var (tool, args) in new[]
        {
            ("import", "-window root"),
            ("scrot", ""),
        })
        {
            try
            {
                var path = Path.Combine(dir, $"screen_{DateTime.UtcNow:yyyyMMdd_HHmmss}.png");
                var psi = new ProcessStartInfo(tool, $"{args} \"{path}\"")
                {
                    UseShellExecute = false,
                    RedirectStandardError = true,
                };
                using var p = Process.Start(psi);
                if (p is null) continue;
                if (!p.WaitForExit(3000)) { try { p.Kill(); } catch { } continue; }
                if (p.ExitCode == 0 && File.Exists(path)) return path;
            }
            catch { /* 尝试下一个工具 */ }
        }
        return null;
    }
}
