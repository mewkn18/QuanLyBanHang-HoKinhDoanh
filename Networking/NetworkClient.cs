using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Common.Protocol;

namespace Common.Networking
{
    public enum ConnectionState
    {
        Disconnected,
        Connecting,
        Connected,
        Reconnecting
    }

    public class NetworkClient : IDisposable
    {
        private string _host = "127.0.0.1";
        private int _port = 5000;

        private TcpClient? _tcpClient;
        private NetworkStream? _stream;

        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private readonly ConcurrentDictionary<string, TaskCompletionSource<Message>> _pendingRequests = new();

        private CancellationTokenSource? _clientCts;
        private CancellationTokenSource? _connectionCts;

        private long _lastPongTicks;
        private int _reconnectLoopRunning; // 0 = false, 1 = true
        private bool _manualDisconnect;

        // Cấu hình Heartbeat & Auto-Reconnect
        public bool AutoReconnect { get; set; } = true;
        public int PingIntervalMs { get; set; } = 10_000;    // Gửi PING mỗi 10 giây
        public int PongTimeoutMs { get; set; } = 25_000;     // Quá 25 giây không thấy PONG => mất mạng
        public int ReconnectDelayMs { get; set; } = 3_000;   // Thử nối lại mỗi 3 giây

        public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
        public bool IsConnected => State == ConnectionState.Connected && _tcpClient?.Connected == true;

        /// <summary>
        /// Bắn ra khi có tin đẩy từ Server (vd: STOCK_UPDATED, NEW_ORDER_NOTIFY).
        /// </summary>
        public event Action<Message>? PushMessageReceived;

        /// <summary>
        /// Bắn ra mỗi khi trạng thái kết nối thay đổi (dùng để cập nhật thanh trạng thái trên WinForms).
        /// </summary>
        public event Action<ConnectionState>? ConnectionStateChanged;

        /// <summary>
        /// Bắn ra ngay khi tự kết nối lại thành công (Client có thể dùng để tự gửi lại LOGIN nếu cần).
        /// </summary>
        public event Action? Reconnected;

        /// <summary>
        /// Bắn log sự kiện mạng để debug hoặc ghi nhận kiểm thử.
        /// </summary>
        public event Action<string>? LogMessage;

        /// <summary>
        /// Kết nối lần đầu tới Server (mặc định port 5000).
        /// </summary>
        public async Task<bool> ConnectAsync(string host, int port = 5000, int timeoutMs = 5000)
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

        /// <summary>
        /// Ngắt kết nối chủ động (không tự kết nối lại).
        /// </summary>
        public async Task DisconnectAsync()
        {
            _manualDisconnect = true;
            _clientCts?.Cancel();
            CloseUnderlyingSocket();
            FailAllPendingRequests(new OperationCanceledException("Client đã chủ động ngắt kết nối."));
            SetState(ConnectionState.Disconnected);
            await Task.CompletedTask;
        }

        /// <summary>
        /// Gửi yêu cầu bất đồng bộ và chờ phản hồi khớp RequestId từ Server.
        /// </summary>
        public async Task<Message> SendRequestAsync(string type, object? payload = null, int timeoutMs = 10_000)
        {
            if (!IsConnected)
                throw new InvalidOperationException("Chưa kết nối tới Server.");

            string reqId = Guid.NewGuid().ToString("N");
            var message = Message.Create(type, payload, reqId);
            var tcs = new TaskCompletionSource<Message>(TaskCreationOptions.RunContinuationsAsynchronously);

            _pendingRequests[reqId] = tcs;

            try
            {
                await SendRawAsync(message).ConfigureAwait(false);

                using var timeoutCts = new CancellationTokenSource(timeoutMs);
                using var reg = timeoutCts.Token.Register(() =>
                    tcs.TrySetException(new TimeoutException($"Hết thời gian chờ phản hồi cho lệnh {type}.")));

                return await tcs.Task.ConfigureAwait(false);
            }
            finally
            {
                _pendingRequests.TryRemove(reqId, out _);
            }
        }

        /// <summary>
        /// Gửi gói tin một chiều (không cần chờ phản hồi).
        /// </summary>
        public async Task SendOneWayAsync(string type, object? payload = null)
        {
            if (!IsConnected)
                throw new InvalidOperationException("Chưa kết nối tới Server.");

            var message = Message.Create(type, payload);
            await SendRawAsync(message).ConfigureAwait(false);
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
                await PacketFramer.WriteMessageAsync(stream, message, ct).ConfigureAwait(false);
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

                // Khởi chạy song song luồng nhận gói tin và luồng Heartbeat PING/PONG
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
                    Message? msg = await PacketFramer.ReadMessageAsync(stream, ct).ConfigureAwait(false);
                    if (msg == null)
                    {
                        Log("Server đã đóng kết nối.");
                        break;
                    }

                    // Mọi gói tin nhận được đều chứng tỏ kết nối còn sống
                    Interlocked.Exchange(ref _lastPongTicks, Environment.TickCount64);

                    // 1. Xử lý PONG / PING
                    if (msg.Type == MessageType.PONG)
                        continue;

                    if (msg.Type == MessageType.PING)
                    {
                        _ = SendRawAsync(Message.Create(MessageType.PONG));
                        continue;
                    }

                    // 2. Nếu khớp RequestId đang chờ => trả kết quả cho hàm SendRequestAsync
                    if (!string.IsNullOrEmpty(msg.RequestId) &&
                        _pendingRequests.TryRemove(msg.RequestId, out var tcs))
                    {
                        tcs.TrySetResult(msg);
                        continue;
                    }

                    // 3. Ngược lại là tin đẩy từ Server (STOCK_UPDATED, NEW_ORDER_NOTIFY...)
                    try
                    {
                        PushMessageReceived?.Invoke(msg);
                    }
                    catch (Exception handlerEx)
                    {
                        Log($"Lỗi trong hàm xử lý tin đẩy {msg.Type}: {handlerEx.Message}");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Hủy bình thường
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

                    await SendRawAsync(Message.Create(MessageType.PING)).ConfigureAwait(false);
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

            // Đảm bảo chỉ có duy nhất 1 vòng lặp Reconnect chạy tại một thời điểm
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
                // Client đóng ứng dụng trong lúc đang reconnect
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
            _clientCts?.Cancel();
            CloseUnderlyingSocket();
            _clientCts?.Dispose();
            _sendLock.Dispose();
        }
    }
}