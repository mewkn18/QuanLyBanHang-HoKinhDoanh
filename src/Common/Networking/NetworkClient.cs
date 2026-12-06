using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Common;

namespace Common.Networking;

public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Reconnecting
}

public sealed class NetworkClient : IDisposable
{
    private string _host = "127.0.0.1";
    private int _port = Protocol.DefaultPort;

    private TcpClient? _tcpClient;
    private NetworkStream? _stream;

    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<Message>> _pendingRequests = new();

    private CancellationTokenSource? _clientCts;
    private CancellationTokenSource? _connectionCts;

    private long _lastPongTicks;
    private int _reconnectLoopRunning;
    private bool _manualDisconnect;

    // Cấu hình Heartbeat & Auto-Reconnect
    public bool AutoReconnect { get; set; } = true;
    public int PingIntervalMs { get; set; } = 10_000;
    public int PongTimeoutMs { get; set; } = 25_000;
    public int ReconnectDelayMs { get; set; } = 3_000;

    /// <summary>Token phiên làm việc tự động lưu sau LOGIN_OK và tự gắn vào mọi request.</summary>
    public string? Token { get; private set; }

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
    public bool IsConnected => State == ConnectionState.Connected && _tcpClient?.Connected == true;

    /// <summary>Bắn ra khi Server đẩy thông báo (STOCK_UPDATED, NEW_ORDER_NOTIFY...).</summary>
    public event Action<Message>? PushMessageReceived;

    /// <summary>Bắn ra khi trạng thái kết nối thay đổi.</summary>
    public event Action<ConnectionState>? ConnectionStateChanged;

    /// <summary>Bắn ra sau khi tự kết nối lại thành công.</summary>
    public event Action? Reconnected;

    /// <summary>Log sự kiện mạng để debug hoặc kiểm thử.</summary>
    public event Action<string>? LogMessage;

    /// <summary>Kết nối tới Server (mặc định cổng 5000).</summary>
    public async Task<bool> ConnectAsync(string host, int port = Protocol.DefaultPort, int timeoutMs = 5000)
    {
        _host = host;
        _port = port;
        _manualDisconnect = false;

        _clientCts?.Cancel();
        _clientCts?.Dispose();
        _clientCts = new CancellationTokenSource();

        SetState(ConnectionState.Connecting);
        bool ok = await TryOpenConnectionAsync(timeoutMs, _clientCts.Token).ConfigureAwait(false);

        if (!ok)
        {
            SetState(ConnectionState.Disconnected);
        }

        return ok;
    }

    /// <summary>Ngắt kết nối chủ động (không tự kết nối lại) và xóa token.</summary>
    public Task DisconnectAsync()
    {
        _manualDisconnect = true;
        Token = null;
        _clientCts?.Cancel();
        CloseUnderlyingSocket();
        FailAllPendingRequests(new OperationCanceledException("Client đã chủ động ngắt kết nối."));
        SetState(ConnectionState.Disconnected);
        return Task.CompletedTask;
    }

    /// <summary>Xóa token hiện tại trên client.</summary>
    public void ClearToken() => Token = null;

    /// <summary>Gửi request theo type + data và chờ response khớp RequestId. Tự động gắn Token.</summary>
    public Task<Message> SendRequestAsync(string type, object? data = null, int timeoutMs = 10_000)
    {
        string reqId = Guid.NewGuid().ToString("N");
        var message = Message.Create(type, data, requestId: reqId, token: Token);
        return SendRequestAsync(message, timeoutMs);
    }

    /// <summary>Gửi đối tượng Message đã tạo sẵn và chờ response khớp RequestId. Tự gắn RequestId và Token nếu thiếu.</summary>
    public async Task<Message> SendRequestAsync(Message message, int timeoutMs = 10_000)
    {
        if (!IsConnected)
            throw new InvalidOperationException("Chưa kết nối tới Server.");

        if (string.IsNullOrWhiteSpace(message.RequestId))
            message.RequestId = Guid.NewGuid().ToString("N");

        if (string.IsNullOrWhiteSpace(message.Token) && !string.IsNullOrWhiteSpace(Token))
            message.Token = Token;

        string reqId = message.RequestId;
        var tcs = new TaskCompletionSource<Message>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[reqId] = tcs;

        try
        {
            await SendRawAsync(message).ConfigureAwait(false);

            using var timeoutCts = new CancellationTokenSource(timeoutMs);
            using var reg = timeoutCts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException($"Hết thời gian chờ phản hồi cho lệnh {message.Type}.")));

            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            _pendingRequests.TryRemove(reqId, out _);

            if (string.Equals(message.Type, MessageTypes.Logout, StringComparison.OrdinalIgnoreCase))
            {
                Token = null;
            }
        }
    }

    /// <summary>Gửi gói tin một chiều (không chờ phản hồi). Tự động gắn Token.</summary>
    public async Task SendOneWayAsync(string type, object? data = null)
    {
        if (!IsConnected)
            throw new InvalidOperationException("Chưa kết nối tới Server.");

        var message = Message.Create(type, data, token: Token);
        await SendRawAsync(message).ConfigureAwait(false);

        if (string.Equals(type, MessageTypes.Logout, StringComparison.OrdinalIgnoreCase))
        {
            Token = null;
        }
    }

    private async Task SendRawAsync(Message message)
    {
        var stream = _stream;
        if (stream == null)
            throw new InvalidOperationException("Luồng mạng không khả dụng.");

        await _sendLock.WaitAsync().ConfigureAwait(false);
        try
        {
            var ct = _connectionCts?.Token ?? CancellationToken.None;
            await FrameCodec.WriteAsync(stream, message, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log($"Lỗi khi gửi {message.Type}: {ex.Message}");
            TriggerConnectionLost();
            throw;
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task<bool> TryOpenConnectionAsync(int timeoutMs, CancellationToken ct)
    {
        CloseUnderlyingSocket();

        var tcp = new TcpClient { NoDelay = true };
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeoutMs);

            await tcp.ConnectAsync(_host, _port, timeoutCts.Token).ConfigureAwait(false);

            _tcpClient = tcp;
            _stream = tcp.GetStream();
            _connectionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _lastPongTicks = Environment.TickCount64;

            SetState(ConnectionState.Connected);
            Log($"Đã kết nối tới {_host}:{_port}");

            _ = Task.Run(() => ReceiveLoopAsync(_stream, _connectionCts.Token));
            _ = Task.Run(() => HeartbeatLoopAsync(_connectionCts.Token));

            return true;
        }
        catch (Exception ex)
        {
            tcp.Dispose();
            Log($"Kết nối tới {_host}:{_port} thất bại: {ex.Message}");
            return false;
        }
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                Message? msg = await FrameCodec.ReadAsync(stream, ct).ConfigureAwait(false);
                if (msg == null)
                {
                    Log("Server đã đóng kết nối.");
                    break;
                }

                Interlocked.Exchange(ref _lastPongTicks, Environment.TickCount64);

                // 1. Giữ kết nối PING / PONG
                if (msg.Type == MessageTypes.Pong)
                    continue;

                if (msg.Type == MessageTypes.Ping)
                {
                    _ = SendRawAsync(Message.Create(MessageTypes.Pong, token: Token));
                    continue;
                }

                // 2. Tự động lưu token ngay trước khi trả LOGIN_OK cho caller
                if (msg.Type == MessageTypes.LoginOk)
                {
                    string? extracted = ExtractToken(msg);
                    if (!string.IsNullOrWhiteSpace(extracted))
                    {
                        Token = extracted;
                        Log("Đã lưu token phiên đăng nhập.");
                    }
                }

                // 3. Khớp RequestId đang chờ -> trả về cho SendRequestAsync
                if (!string.IsNullOrWhiteSpace(msg.RequestId) &&
                    _pendingRequests.TryRemove(msg.RequestId, out var tcs))
                {
                    tcs.TrySetResult(msg);
                    continue;
                }

                // 4. Tin đẩy từ Server (STOCK_UPDATED, NEW_ORDER_NOTIFY...)
                try
                {
                    PushMessageReceived?.Invoke(msg);
                }
                catch (Exception handlerEx)
                {
                    Log($"Lỗi xử lý tin đẩy {msg.Type}: {handlerEx.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Hủy bình thường khi đóng kết nối
        }
        catch (Exception ex)
        {
            Log($"Đứt luồng nhận dữ liệu: {ex.Message}");
        }
        finally
        {
            TriggerConnectionLost();
        }
    }

    private static string? ExtractToken(Message msg)
    {
        if (!string.IsNullOrWhiteSpace(msg.Token))
            return msg.Token;

        if (msg.Data is { ValueKind: JsonValueKind.Object } data)
        {
            foreach (var prop in data.EnumerateObject())
            {
                if (string.Equals(prop.Name, "token", StringComparison.OrdinalIgnoreCase) &&
                    prop.Value.ValueKind == JsonValueKind.String)
                {
                    string? val = prop.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(val))
                        return val;
                }
            }
        }

        return null;
    }

    private async Task HeartbeatLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(PingIntervalMs, ct).ConfigureAwait(false);

                long elapsed = Environment.TickCount64 - Interlocked.Read(ref _lastPongTicks);
                if (elapsed > PongTimeoutMs)
                {
                    Log($"Quá {PongTimeoutMs}ms không nhận PONG. Xác định mất kết nối.");
                    TriggerConnectionLost();
                    break;
                }

                await SendRawAsync(Message.Create(MessageTypes.Ping, token: Token)).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Dừng heartbeat khi mất/ngắt kết nối
        }
        catch (Exception ex)
        {
            Log($"Lỗi gửi PING: {ex.Message}");
            TriggerConnectionLost();
        }
    }

    private void TriggerConnectionLost()
    {
        if (_manualDisconnect) return;

        CloseUnderlyingSocket();
        FailAllPendingRequests(new IOException("Mất kết nối tới Server."));

        if (!AutoReconnect)
        {
            SetState(ConnectionState.Disconnected);
            return;
        }

        if (Interlocked.CompareExchange(ref _reconnectLoopRunning, 1, 0) == 0)
        {
            _ = Task.Run(ReconnectLoopAsync);
        }
    }

    private async Task ReconnectLoopAsync()
    {
        SetState(ConnectionState.Reconnecting);
        var ct = _clientCts?.Token ?? CancellationToken.None;
        int attempt = 0;

        try
        {
            while (!ct.IsCancellationRequested && !_manualDisconnect)
            {
                attempt++;
                Log($"Đang thử kết nối lại lần {attempt} sau {ReconnectDelayMs}ms...");
                await Task.Delay(ReconnectDelayMs, ct).ConfigureAwait(false);

                if (await TryOpenConnectionAsync(5000, ct).ConfigureAwait(false))
                {
                    Log("Tự kết nối lại thành công!");
                    Reconnected?.Invoke();
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Đóng ứng dụng trong lúc reconnect
        }
        finally
        {
            Interlocked.Exchange(ref _reconnectLoopRunning, 0);
            if (!IsConnected)
                SetState(ConnectionState.Disconnected);
        }
    }

    private void CloseUnderlyingSocket()
    {
        try { _connectionCts?.Cancel(); } catch { }
        try { _connectionCts?.Dispose(); } catch { }
        _connectionCts = null;

        try { _stream?.Close(); } catch { }
        try { _tcpClient?.Close(); } catch { }
        _stream = null;
        _tcpClient = null;
    }

    private void FailAllPendingRequests(Exception ex)
    {
        foreach (var kv in _pendingRequests)
        {
            if (_pendingRequests.TryRemove(kv.Key, out var tcs))
                tcs.TrySetException(ex);
        }
    }

    private void SetState(ConnectionState newState)
    {
        if (State == newState) return;
        State = newState;
        ConnectionStateChanged?.Invoke(newState);
    }

    private void Log(string text)
    {
        LogMessage?.Invoke($"[{DateTime.Now:HH:mm:ss}] {text}");
    }

    public void Dispose()
    {
        _manualDisconnect = true;
        Token = null;
        _clientCts?.Cancel();
        CloseUnderlyingSocket();
        _clientCts?.Dispose();
        _sendLock.Dispose();
    }
}