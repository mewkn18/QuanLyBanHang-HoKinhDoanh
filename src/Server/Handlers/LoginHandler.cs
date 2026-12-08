using Common;
using Server.Services;

namespace Server.Handlers;

/// <summary>
/// LOGIN: data = { username, password } -> LOGIN_OK: data = { token, role, fullName, userId }.
/// Tra bảng NhanVien qua AuthService (mật khẩu salt + SHA-256). Sai mật khẩu, tài khoản khóa:
/// AuthService ném AppException, MessageDispatcher đổi thành ERROR { code, message }.
/// </summary>
public sealed class LoginHandler : IMessageHandler
{
    private sealed record LoginRequest(string? Username, string? Password);

    public string Type => MessageTypes.Login;
    public bool RequiresAuth => false;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var req = request.GetData<LoginRequest>();
        string? ip = session.Endpoint.Split(':')[0];

        UserInfo user = await AuthService.LoginAsync(req?.Username, req?.Password, ip);

        // CSDL lưu QUANLY/THUNGAN, giao thức dùng ChuHo/ThuNgan.
        string role = ToProtocolRole(user.Role);
        string token = Guid.NewGuid().ToString("N");
        session.SetLoggedIn(token, user.Username, user.FullName, role, user.Id);
        Console.WriteLine($"[login] {user.Username} ({role}) từ {session.Endpoint}");

        return Message.Create(MessageTypes.LoginOk, new { token, role, fullName = user.FullName, userId = user.Id });
    }

    public static string ToProtocolRole(string dbRole) => dbRole switch
    {
        "QUANLY" => Roles.ChuHo,
        "THUNGAN" => Roles.ThuNgan,
        _ => throw new AppException("BAD_ROLE", $"Vai trò '{dbRole}' trong CSDL không hợp lệ."),
    };
}
