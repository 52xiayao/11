namespace OfflineExecutor.Core.Perception;

/// <summary>感知层 - 输入监听。只负责采集输入事件，不做任何判断 / 不触发动作。</summary>
public interface IInputListener : IDisposable
{
    bool IsListening { get; }

    void Start();

    void Stop();

    /// <summary>取出自上次调用以来缓冲的事件（非阻塞）。</summary>
    IReadOnlyList<InputEvent> Drain();
}
