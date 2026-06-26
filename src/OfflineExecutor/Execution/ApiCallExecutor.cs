using System.Net.Http.Headers;
using System.Text;
using OfflineExecutor.Core.Execution;
using OfflineExecutor.Core.Models;

namespace OfflineExecutor.Execution;

/// <summary>执行层 - API 调用。只执行 step，不做任何决策。</summary>
public sealed class ApiCallExecutor : IStepExecutor
{
    private static readonly HttpClient Client = new() { Timeout = Timeout.InfiniteTimeSpan };

    public bool CanHandle(Step step) => step.OperationType == OperationType.Api;

    public async Task<StepResult> ExecuteAsync(Step step, StepExecutionContext ctx, CancellationToken ct = default)
    {
        var url = step.Get("url", string.Empty);
        if (string.IsNullOrWhiteSpace(url))
            return StepResult.Fail("缺少 url 参数", retryable: false);

        var method = step.Action.ToLowerInvariant() switch
        {
            "get" => HttpMethod.Get,
            "post" => HttpMethod.Post,
            "put" => HttpMethod.Put,
            "delete" => HttpMethod.Delete,
            "patch" => HttpMethod.Patch,
            _ => HttpMethod.Get,
        };

        var timeoutMs = step.Get("timeoutMs", 30_000);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);

        using var req = new HttpRequestMessage(method, url);
        ApplyHeaders(req, step);

        var body = step.Get("body", string.Empty);
        if (!string.IsNullOrEmpty(body))
        {
            var contentType = step.Get("contentType", "application/json");
            req.Content = new StringContent(body, Encoding.UTF8, contentType);
        }

        try
        {
            using var resp = await Client.SendAsync(req, cts.Token);
            var text = await resp.Content.ReadAsStringAsync(cts.Token);
            if (!resp.IsSuccessStatusCode)
                return StepResult.Fail($"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}: {Truncate(text)}", retryable: true);
            return StepResult.Ok(Truncate(text));
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return StepResult.Fail($"请求超时（{timeoutMs}ms）：{url}", retryable: true);
        }
    }

    private static void ApplyHeaders(HttpRequestMessage req, Step step)
    {
        if (!step.Parameters.TryGetValue("headers", out var h) || h is null) return;
        if (h is not System.Collections.IDictionary dict) return;
        foreach (System.Collections.DictionaryEntry e in dict)
            if (e.Key is string k && e.Value is string v)
                req.Headers.TryAddWithoutValidation(k, v);
    }

    private static string Truncate(string s, int max = 2000) =>
        s.Length <= max ? s : s[..max] + $"…(+{s.Length - max} chars)";
}
