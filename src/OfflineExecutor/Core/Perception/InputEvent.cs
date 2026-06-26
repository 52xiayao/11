namespace OfflineExecutor.Core.Perception;

/// <summary>输入事件。感知层只记录，不响应。</summary>
public sealed class InputEvent
{
    public enum InputKind { KeyDown, KeyUp, MouseDown, MouseUp, MouseMove }

    public InputKind Kind { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    /// <summary>键盘按键名 / 鼠标按钮（Left/Right/Middle）。</summary>
    public string? Code { get; init; }

    public int? X { get; init; }
    public int? Y { get; init; }

    public override string ToString() =>
        Kind switch
        {
            InputKind.MouseMove => $"{Kind} ({X},{Y})",
            _ => $"{Kind} {Code}",
        };
}
