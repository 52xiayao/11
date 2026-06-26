using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Scheduling;

/// <summary>
/// 任务 DSL 解析器。把高层任务描述拆成 step 描述。
/// 行格式：<c>op:action key=value key="value with space"</c>
/// op ∈ ui / file / system / api；以 # 开头为注释，空行忽略。
/// </summary>
public static class TaskDsl
{
    public static IReadOnlyList<Step> Parse(string taskId, string description)
    {
        var steps = new List<Step>();
        var order = 0;
        foreach (var rawLine in description.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            var colon = line.IndexOf(':');
            if (colon <= 0)
                throw new FormatException($"DSL 第 {order + 1} 行缺少 'op:action'：{line}");

            var op = line[..colon].Trim().ToLowerInvariant();
            var rest = line[(colon + 1)..].Trim();

            // rest = action key=val key="..."
            var (action, paramTokens) = SplitActionAndParams(rest);

            var step = new Step
            {
                TaskId = taskId,
                Order = order++,
                OperationType = ParseOp(op),
                Action = action,
            };
            foreach (var (k, v) in paramTokens)
                step.Parameters[k] = v;
            steps.Add(step);
        }
        return steps;
    }

    private static OperationType ParseOp(string op) => op switch
    {
        "ui" => OperationType.Ui,
        "file" => OperationType.File,
        "system" => OperationType.System,
        "api" => OperationType.Api,
        _ => throw new FormatException($"未知操作类型 '{op}'，应为 ui/file/system/api"),
    };

    private static (string action, List<(string k, string v)> ps) SplitActionAndParams(string rest)
    {
        var ps = new List<(string k, string v)>();
        var tokens = Tokenize(rest);
        if (tokens.Count == 0)
            throw new FormatException("缺少 action");

        var action = tokens[0];
        for (var i = 1; i < tokens.Count; i++)
        {
            var tok = tokens[i];
            var eq = tok.IndexOf('=');
            if (eq <= 0)
                throw new FormatException($"参数格式错误（应为 key=value）：{tok}");
            ps.Add((tok[..eq], tok[(eq + 1)..]));
        }
        return (action, ps);
    }

    /// <summary>分词：以空白分隔，双引号内可含空格（引号可在 token 任意位置，如 key="a b"）。</summary>
    private static List<string> Tokenize(string s)
    {
        var tokens = new List<string>();
        var i = 0;
        while (i < s.Length)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            if (i >= s.Length) break;

            var sb = new System.Text.StringBuilder();
            while (i < s.Length && !char.IsWhiteSpace(s[i]))
            {
                if (s[i] == '"')
                {
                    i++; // 跳过开引号
                    while (i < s.Length && s[i] != '"')
                    {
                        if (s[i] == '\\' && i + 1 < s.Length) { sb.Append(s[i + 1]); i += 2; }
                        else { sb.Append(s[i]); i++; }
                    }
                    if (i < s.Length && s[i] == '"') i++; // 跳过闭引号
                }
                else
                {
                    sb.Append(s[i]);
                    i++;
                }
            }
            tokens.Add(sb.ToString());
        }
        return tokens;
    }
}
