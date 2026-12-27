using System;
using System.Threading;
using System.Threading.Tasks;

namespace VrcModelRipper;

// V1.4.1 Open Source: cloud queue backend has been removed.
// This class never opens a socket or contacts any server.
internal sealed class BackendApiException : Exception
{
    public BackendApiException(string message) : base(message) { }
}

internal sealed class BackendLease
{
    public int HttpStatus { get; init; } = 503;
    public string Token { get; init; } = "";
    public string User { get; init; } = "";
    public string Status { get; init; } = "disabled";
    public int Position { get; init; }
    public int Total { get; init; }
    public int Capacity { get; init; }
    public int FreeWorkers { get; init; }
    public int WorkerId { get; init; }
    public string WorkerName { get; init; } = "";
    public string Host { get; init; } = "";
    public int Tcp { get; init; }
    public int Http { get; init; }
    public int RemainingSeconds { get; init; }
    public int LeaseSeconds { get; init; }
    public int SessionLimitSeconds { get; init; }
    public long HardDeadline { get; init; }
    public string Reason { get; init; } = "";
    public string Message { get; init; } = "";
}

internal sealed class QueueBackendClient
{
    public string ClientId { get; } = "open-source-local-only";
    public QueueBackendClient(string _) { }

    private static Task<BackendLease> Disabled()
        => Task.FromException<BackendLease>(new BackendApiException("此 V1.4.1 开源版已移除云端队列/后端/EOS 连接，仅支持本地缓存工作台与导出。"));

    public Task<BackendLease> AcquireAsync(CancellationToken ct) => Disabled();
    public Task<BackendLease> StatusAsync(string token, CancellationToken ct) => Disabled();
    public Task<BackendLease> HeartbeatAsync(string token, CancellationToken ct) => Disabled();
    public Task ReleaseAsync(string token, string reason, CancellationToken ct) => Task.CompletedTask;
}
