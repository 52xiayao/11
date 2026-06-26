using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Execution;

/// <summary>执行层 - 文件操作。只执行 step，不做任何决策。</summary>
public sealed class FileOpsExecutor : IStepExecutor
{
    public bool CanHandle(Step step) => step.OperationType == OperationType.File;

    public Task<StepResult> ExecuteAsync(Step step, StepExecutionContext ctx, CancellationToken ct = default)
    {
        try
        {
            var result = step.Action.ToLowerInvariant() switch
            {
                "write" => Write(step, ctx),
                "read" => Read(step, ctx),
                "append" => Append(step, ctx),
                "delete" => Delete(step, ctx),
                "move" => Move(step, ctx),
                "copy" => Copy(step, ctx),
                "mkdir" => Mkdir(step, ctx),
                _ => StepResult.Fail($"未知文件操作 action：{step.Action}", retryable: false),
            };
            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            return Task.FromResult(StepResult.Fail($"{ex.GetType().Name}: {ex.Message}"));
        }
    }

    private static StepResult Write(Step step, StepExecutionContext ctx)
    {
        var path = ResolvePath(step, ctx);
        var content = step.Get("content", string.Empty);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return StepResult.Ok($"wrote {content.Length} bytes -> {path}");
    }

    private static StepResult Read(Step step, StepExecutionContext ctx)
    {
        var path = ResolvePath(step, ctx);
        if (!File.Exists(path)) return StepResult.Fail($"文件不存在：{path}", retryable: false);
        var content = File.ReadAllText(path);
        return StepResult.Ok(content);
    }

    private static StepResult Append(Step step, StepExecutionContext ctx)
    {
        var path = ResolvePath(step, ctx);
        var content = step.Get("content", string.Empty);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path, content);
        return StepResult.Ok($"appended {content.Length} bytes -> {path}");
    }

    private static StepResult Delete(Step step, StepExecutionContext ctx)
    {
        var path = ResolvePath(step, ctx);
        if (File.Exists(path)) { File.Delete(path); return StepResult.Ok($"deleted file {path}"); }
        if (Directory.Exists(path)) { Directory.Delete(path, recursive: true); return StepResult.Ok($"deleted dir {path}"); }
        return StepResult.Fail($"路径不存在：{path}", retryable: false);
    }

    private static StepResult Move(Step step, StepExecutionContext ctx)
    {
        var from = ResolvePath(step, ctx, "from");
        var to = ResolvePath(step, ctx, "to");
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        if (Directory.Exists(from)) Directory.Move(from, to);
        else File.Move(from, to);
        return StepResult.Ok($"moved {from} -> {to}");
    }

    private static StepResult Copy(Step step, StepExecutionContext ctx)
    {
        var from = ResolvePath(step, ctx, "from");
        var to = ResolvePath(step, ctx, "to");
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        if (Directory.Exists(from)) CopyDirectory(from, to);
        else File.Copy(from, to, overwrite: true);
        return StepResult.Ok($"copied {from} -> {to}");
    }

    private static StepResult Mkdir(Step step, StepExecutionContext ctx)
    {
        var path = ResolvePath(step, ctx);
        Directory.CreateDirectory(path);
        return StepResult.Ok($"mkdir {path}");
    }

    private static string ResolvePath(Step step, StepExecutionContext ctx, string key = "path")
    {
        var p = step.Get(key, string.Empty);
        return Path.IsPathRooted(p) ? p : Path.Combine(ctx.WorkingDirectory, p);
    }

    private static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.EnumerateFiles(src))
            File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), overwrite: true);
        foreach (var d in Directory.EnumerateDirectories(src))
            CopyDirectory(d, Path.Combine(dst, Path.GetFileName(d)));
    }
}
