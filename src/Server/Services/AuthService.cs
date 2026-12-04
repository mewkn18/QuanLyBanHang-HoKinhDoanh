using System.Data;
using Microsoft.Data.SqlClient;
using Server.Data;

namespace Server.Services;

public static class AuthService
{
    public static async Task<UserInfo> LoginAsync(string? username, string? password, string? ip)
    {
        username = (username ?? "").Trim();
        if (username.Length == 0 || username.Length > 50 || string.IsNullOrEmpty(password))
            throw new AppException("INVALID_INPUT", "Nhập tên đăng nhập và mật khẩu.");

        await using var conn = await Db.OpenAsync();

        UserInfo? user = null;
        string salt = "";
        byte[] hash = Array.Empty<byte>();

        await using (var cmd = new SqlCommand(
            "SELECT MaNV, TenDangNhap, Salt, MatKhauHash, HoTen, VaiTro, HoatDong " +
            "FROM dbo.NhanVien WHERE TenDangNhap = @u", conn).With("@u", SqlDbType.VarChar, username, 50))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            if (await r.ReadAsync())
            {
                salt = r.GetString(2);
                hash = (byte[])r[3];
                user = new UserInfo(r.GetInt32(0), r.GetString(1), r.GetString(4), r.GetString(5), r.GetBoolean(6));
            }
        }

        if (user is null || !PasswordHasher.Verify(salt, password, hash))
        {
            await LogAsync(conn, user?.Id, username, "LOGIN_FAIL", ip);
            throw new AppException("BAD_CREDENTIALS", "Sai tên đăng nhập hoặc mật khẩu.");
        }
        if (!user.Active)
        {
            await LogAsync(conn, user.Id, username, "LOGIN_FAIL", ip);
            throw new AppException("ACCOUNT_LOCKED", "Tài khoản đã bị khóa.");
        }

        await LogAsync(conn, user.Id, username, "LOGIN_OK", ip);
        return user;
    }

    public static async Task LogoutAsync(UserInfo user, string? ip)
    {
        await using var conn = await Db.OpenAsync();
        await LogAsync(conn, user.Id, user.Username, "LOGOUT", ip);
    }

    private static async Task LogAsync(SqlConnection conn, int? userId, string username, string action, string? ip)
    {
        await using var cmd = new SqlCommand(
            "INSERT dbo.NhatKyDangNhap(MaNV, TenDangNhap, HanhDong, DiaChiIP) VALUES (@id, @u, @a, @ip)", conn)
            .With("@id", SqlDbType.Int, userId)
            .With("@u", SqlDbType.VarChar, username, 50)
            .With("@a", SqlDbType.VarChar, action, 12)
            .With("@ip", SqlDbType.VarChar, ip, 45);
        await cmd.ExecuteNonQueryAsync();
    }
}