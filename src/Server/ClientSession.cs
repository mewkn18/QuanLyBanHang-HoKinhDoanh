using System.Net.Sockets;
using Common;

namespace Server;

/// <summary>Một client đang kết nối: socket + thông tin đăng nhập (nếu đã đăng nhập).</summary>
public sealed class ClientSession
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public ClientSession(TcpClient tcp)
    {
        Tcp = tcp;
        Stream = tcp.GetStream();
        Id = Guid.NewGuid().ToString("N")[..8];
        Endpoint = tcp.Client.RemoteEndPoint?.ToString() ?? "?";
    }

    public string Id { get; }
    /// <summary>Thời điểm client kết nối tới server.</summary>
    public DateTime ConnectedAt { get; } = DateTime.Now;
    public string Endpoint { get; }
    public TcpClient Tcp { get; }
    public NetworkStream Stream { get; }

    public string? Token { get; private set; }
    /// <summary>MaNV trong CSDL của người đang đăng nhập (dùng khi lưu hóa đơn, nhập kho).</summary>
    public int UserId { get; private set; }
    public string? Username { get; private set; }
    public string? FullName { get; private set; }
    public string? Role { get; private set; }
    public bool IsLoggedIn => Token != null;

    public void SetLoggedIn(string token, string username, string fullName, string role, int userId = 0)
    {
        UserId = userId;
        Token = token; Username = username; FullName = fullName; Role = role;
    }

    public void SetLoggedOut()
    {
        UserId = 0; Token = null; Username = null; FullName = null; Role = null;
    }

    /// <summary>Gửi một gói tin. Có khóa vì nhiều luồng (trả lời + đẩy thông báo) có thể cùng ghi vào một socket.</summary>
    public async Task<bool> SendAsync(Message message)
    {
        await _writeLock.WaitAsync();
        try
        {
            await FrameCodec.WriteAsync(Stream, message);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            return false;   // client đã mất kết nối
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Close()
    {
        try { Tcp.Close(); } catch { /* bỏ qua */ }
    }
}
