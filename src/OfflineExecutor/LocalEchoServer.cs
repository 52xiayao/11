using System.Net;
using System.Text;

namespace OfflineExecutor;

/// <summary>进程内 HTTP 回声服务，供 API 执行器离线演示。</summary>
internal sealed class LocalEchoServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly string _url;
    private CancellationTokenSource? _cts;

    public LocalEchoServer(string url) { _url = url; _listener.Prefixes.Add(url); }

    public string Url => _url;

    public void Start()
    {
        _listener.Start();
        _cts = new CancellationTokenSource();
        _ = Listen(_cts.Token);
    }

    private async Task Listen(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext ctx;
            try { ctx = await _listener.GetContextAsync(); }
            catch { break; }

            var msg = ctx.Request.QueryString["msg"];
            var json = $"{{\"ok\":true,\"echo\":\"{msg ?? ""}\",\"time\":\"{DateTime.UtcNow:O}\"}}";
            ctx.Response.ContentType = "application/json";
            var bytes = Encoding.UTF8.GetBytes(json);
            ctx.Response.ContentLength64 = bytes.Length;
            await ctx.Response.OutputStream.WriteAsync(bytes, ct);
            ctx.Response.Close();
        }
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        try { _listener.Stop(); } catch { }
    }

    public void Dispose() => Stop();
}
