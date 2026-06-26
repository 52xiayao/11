using System.Text.Json;
using System.Text.Json.Serialization;

namespace OfflineExecutor.Core.Models;

/// <summary>
/// 调度层产出的最小执行单元。执行层只认 <see cref="OperationType"/> + <see cref="Action"/> + <see cref="Parameters"/>，
/// 不做任何决策。
/// </summary>
public sealed class Step
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public string TaskId { get; init; } = string.Empty;

    /// <summary>执行顺序，从 0 开始。</summary>
    public int Order { get; init; }

    public OperationType OperationType { get; init; }

    /// <summary>具体动作名，如 file_write / system_run / api_get / mouse_click / keyboard_type。</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>动作参数。值为基础类型 / 字典 / 数组，可被 System.Text.Json 序列化。</summary>
    public Dictionary<string, object?> Parameters { get; init; } = new();

    public StepStatus Status { get; set; } = StepStatus.Pending;

    public StepResult? Result { get; set; }

    /// <summary>已尝试次数（含首次）。用于重试策略判定。</summary>
    public int AttemptCount { get; set; }

    public T Get<T>(string key, T fallback)
    {
        if (!Parameters.TryGetValue(key, out var raw) || raw is null) return fallback;
        if (raw is T typed) return typed;
        if (raw is JsonElement je) return FromJsonElement<T>(je, fallback);
        var t = typeof(T);
        if (t.IsEnum) return (T)Enum.Parse(t, raw.ToString()!, ignoreCase: true);
        return (T)Convert.ChangeType(raw, Nullable.GetUnderlyingType(t) ?? t);
    }

    private static T FromJsonElement<T>(JsonElement je, T fallback)
    {
        var ut = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        if (je.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return fallback;
        if (ut == typeof(string)) return (T)(object)je.GetString()!;
        if (ut == typeof(int)) return (T)(object)je.GetInt32();
        if (ut == typeof(long)) return (T)(object)je.GetInt64();
        if (ut == typeof(bool)) return (T)(object)je.GetBoolean();
        if (ut == typeof(double)) return (T)(object)je.GetDouble();
        if (ut.IsEnum) return (T)Enum.Parse(ut, je.GetString()!, ignoreCase: true);
        return (T)Convert.ChangeType(je.ToString(), ut);
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOpts.Default);

    public static Step FromJson(string json) =>
        JsonSerializer.Deserialize<Step>(json, JsonOpts.Default)!;

    public Step Clone() => new()
    {
        Id = Id,
        TaskId = TaskId,
        Order = Order,
        OperationType = OperationType,
        Action = Action,
        Parameters = new Dictionary<string, object?>(Parameters),
        Status = Status,
        Result = Result,
        AttemptCount = AttemptCount,
    };
}

internal static class JsonOpts
{
    public static readonly JsonSerializerOptions Default = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };
}
