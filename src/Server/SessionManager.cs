using System.Collections.Concurrent;
using Common;

namespace Server;

/// <summary>Bảng các client đang kết nối. Dùng để đẩy thông báo (STOCK_UPDATED, NEW_ORDER_NOTIFY...).</summary>
public sealed class SessionManager
{
    private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();

    public int Count => _sessions.Count;

    /// <summary>Danh sách phiên hiện tại (bản chụp), dùng cho GET_SESSIONS.</summary>
    public IReadOnlyList<ClientSession> All => _sessions.Values.ToList();

    public void Add(ClientSession s) => _sessions[s.Id] = s;
    public void Remove(ClientSession s) => _sessions.TryRemove(s.Id, out _);

    /// <summary>Gửi một gói tin cho mọi client đã đăng nhập thỏa điều kiện filter (null = tất cả).</summary>
    public async Task BroadcastAsync(Message message, Func<ClientSession, bool>? filter = null)
    {
        var targets = _sessions.Values.Where(s => s.IsLoggedIn && (filter?.Invoke(s) ?? true)).ToList();
        await Task.WhenAll(targets.Select(s => s.SendAsync(message)));
    }
}
