using System.Net;
using System.Text;
using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;
using OfflineExecutor.Execution;

namespace OfflineExecutor.Tests;

public class ExecutorsTests
{
    [Fact]
    public async Task FileOps_WriteReadAppend_RoundTrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "oe_test_" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "a.txt");
        var exec = new FileOpsExecutor();
        var ctx = new StepExecutionContext { WorkingDirectory = dir };

        await exec.ExecuteAsync(Step("write", "path", path, "content", "hello"), ctx);
        var read = await exec.ExecuteAsync(Step("read", "path", path), ctx);
        Assert.True(read.Success);
        Assert.Contains("hello", read.Output);

        await exec.ExecuteAsync(Step("append", "path", path, "content", "!"), ctx);
        var read2 = await exec.ExecuteAsync(Step("read", "path", path), ctx);
        Assert.Contains("hello!", read2.Output);

        Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public async Task FileOps_MkdirAndDelete()
    {
        var dir = Path.Combine(Path.GetTempPath(), "oe_test_" + Guid.NewGuid().ToString("N"));
        var exec = new FileOpsExecutor();
        var ctx = new StepExecutionContext { WorkingDirectory = dir };

        var mk = await exec.ExecuteAsync(Step("mkdir", "path", dir), ctx);
        Assert.True(mk.Success);
        Assert.True(Directory.Exists(dir));

        var del = await exec.ExecuteAsync(Step("delete", "path", dir), ctx);
        Assert.True(del.Success);
        Assert.False(Directory.Exists(dir));
    }

    [Fact]
    public async Task FileOps_ReadMissingFile_FailsNotRetryable()
    {
        var exec = new FileOpsExecutor();
        var ctx = new StepExecutionContext { WorkingDirectory = Path.GetTempPath() };
        var r = await exec.ExecuteAsync(Step("read", "path", Path.Combine(Path.GetTempPath(), "nope_" + Guid.NewGuid())), ctx);
        Assert.False(r.Success);
        Assert.False(r.Retryable);
    }

    [Fact]
    public async Task SystemCommand_RunEcho_Succeeds()
    {
        var exec = new SystemCommandExecutor();
        var ctx = new StepExecutionContext();
        var r = await exec.ExecuteAsync(Step("run", "command", OperatingSystem.IsWindows() ? "cmd /c echo hi" : "echo hi"), ctx);
        Assert.True(r.Success);
        Assert.Contains("hi", r.Output);
    }

    [Fact]
    public async Task SystemCommand_MissingCommand_Fails()
    {
        var exec = new SystemCommandExecutor();
        var ctx = new StepExecutionContext();
        var r = await exec.ExecuteAsync(Step("run", "command", ""), ctx);
        Assert.False(r.Success);
        Assert.False(r.Retryable);
    }

    [Fact]
    public async Task ApiCall_GetLocalServer_Succeeds()
    {
        using var server = new EchoServer();
        server.Start();
        var exec = new ApiCallExecutor();
        var ctx = new StepExecutionContext();
        var r = await exec.ExecuteAsync(Step("get", "url", server.Url + "?msg=xyz"), ctx);
        Assert.True(r.Success);
        Assert.Contains("xyz", r.Output);
    }

    [Fact]
    public async Task MouseClick_SimulationMode_Succeeds()
    {
        var exec = new MouseClickExecutor();
        var ctx = new StepExecutionContext { SimulationMode = true };
        var s = new Step { Action = "mouse_click", OperationType = OperationType.Ui };
        s.Parameters["x"] = 10; s.Parameters["y"] = 20; s.Parameters["button"] = "left";
        var r = await exec.ExecuteAsync(s, ctx);
        Assert.True(r.Success);
        Assert.Contains("simulated", r.Output);
    }

    [Fact]
    public async Task Keyboard_SimulationMode_Succeeds()
    {
        var exec = new KeyboardInputExecutor();
        var ctx = new StepExecutionContext { SimulationMode = true };
        var s = new Step { Action = "keyboard_type", OperationType = OperationType.Ui };
        s.Parameters["text"] = "abc";
        var r = await exec.ExecuteAsync(s, ctx);
        Assert.True(r.Success);
    }

    private static Step Step(string action, params object[] kv)
    {
        var s = new Step { Action = action, OperationType = OperationType.File };
        for (var i = 0; i + 1 < kv.Length; i += 2)
            s.Parameters[(string)kv[i]] = kv[i + 1];
        return s;
    }
}

internal sealed class EchoServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly int _port;
    public string Url => $"http://localhost:{_port}/";

    public EchoServer()
    {
        _port = Random.Shared.Next(20000, 30000);
        _listener.Prefixes.Add(Url);
    }

    public void Start()
    {
        _listener.Start();
        _ = _listener.GetContextAsync().ContinueWith(t =>
        {
            var ctx = t.Result;
            var msg = ctx.Request.QueryString["msg"];
            var json = $"{{\"echo\":\"{msg}\"}}";
            var bytes = Encoding.UTF8.GetBytes(json);
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.Close();
        });
    }

    public void Dispose()
    {
        try { _listener.Stop(); } catch { }
    }
}
