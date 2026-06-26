using System.Collections.Concurrent;
using OfflineExecutor.Core;
using OfflineExecutor.Core.Perception;

namespace OfflineExecutor.Perception;

/// <summary>
/// 输入监听器。只采集输入事件并缓冲，不做任何判断 / 不触发动作。
///
/// 说明：真正的全局键鼠监听需要平台相关库（Linux: evdev/XI2；Windows: SetWindowsHookEx；macOS: CGEvent）。
/// 本实现提供线程安全缓冲区与生命周期管理，可作为：
/// 1) 测试桩：通过 <see cref="Inject"/> 注入事件；
/// 2) 真实监听的基类：子类/外部适配器把平台事件转成 <see cref="InputEvent"/> 后调用 Inject。
/// </summary>
public sealed class InputListener : IInputListener
{
    private readonly ConcurrentQueue<InputEvent> _buffer = new();
    private readonly ILog? _log;
    private volatile bool _listening;

    public InputListener(ILog? log = null) => _log = log;

    public bool IsListening => _listening;

    public void Start()
    {
        _listening = true;
        _log?.Debug("InputListener: 开始监听。");
    }

    public void Stop()
    {
        _listening = false;
        _log?.Debug("InputListener: 停止监听。");
    }

    /// <summary>由平台适配器 / 测试调用，把原始事件灌入缓冲区。</summary>
    public void Inject(InputEvent evt)
    {
        if (!_listening) return;
        _buffer.Enqueue(evt);
    }

    public IReadOnlyList<InputEvent> Drain()
    {
        var drained = new List<InputEvent>();
        while (_buffer.TryDequeue(out var evt)) drained.Add(evt);
        return drained;
    }

    public void Dispose() => Stop();
}
