using Common;

namespace Server.Handlers;

/// <summary>
/// LOGIN: data = { username, password } -> LOGIN_OK: data = { token, role, fullName }.
/// TẠM THỜI dùng tài khoản cứng để cả nhóm thử được ngay. TODO(Cao Tài): thay bằng truy vấn SQL Server.
/// </summary>
public sealed class LoginHandler : IMessageHandler
{
    private sealed record LoginRequest(string? Username, string? Password);

    // username -> (password, role, họ tên)
    private static readonly Dictionary<string, (string Password, string Role, string FullName)> FakeUsers = new()
    {
        ["chuho"] = ("123456", Roles.ChuHo, "Chủ hộ"),
        ["nva"] = ("123456", Roles.ThuNgan, "Nguyễn Văn A"),
    };

    public string Type => MessageTypes.Login;
    public bool RequiresAuth => false;

    public Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var req = request.GetData<LoginRequest>();
        if (req?.Username is null || req.Password is null)
            return Task.FromResult<Message?>(Message.Error(ErrorCodes.BadRequest, "Thiếu tên đăng nhập hoặc mật khẩu"));

        if (!FakeUsers.TryGetValue(req.Username, out var u) || u.Password != req.Password)
            return Task.FromResult<Message?>(Message.Error(ErrorCodes.BadRequest, "Sai tên đăng nhập hoặc mật khẩu"));

        string token = Guid.NewGuid().ToString("N");
        session.SetLoggedIn(token, req.Username, u.FullName, u.Role);
        Console.WriteLine($"[login] {req.Username} ({u.Role}) từ {session.Endpoint}");

        return Task.FromResult<Message?>(Message.Create(MessageTypes.LoginOk, new { token, role = u.Role, fullName = u.FullName }));
    }
}
