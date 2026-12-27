using System;

namespace VrcModelRipper;

// V1.4.1 Open Source: remote loopback relay to the backend has been removed.
internal sealed class LocalRelay : IDisposable
{
    public LocalRelay(string host, int tcp, int http) { LocalTcp = 0; LocalHttp = 0; }
    public int LocalTcp { get; }
    public int LocalHttp { get; }
    public void Start() => throw new NotSupportedException("此开源版本已移除云后端中继。");
    public void Dispose() { }
}
