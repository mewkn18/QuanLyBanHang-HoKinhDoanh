using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Server.Data;

namespace Server.Services;

public record SaveUserRequest(int? Id, string Username, string FullName, string Role, string? Password, bool Active);

public static class UserService
{
    public static async Task<List<UserInfo>> GetUsersAsync()
    {
        var list = new List<UserInfo>();
        await using var conn = await Db.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT MaNV, TenDangNhap, HoTen, VaiTro, HoatDong FROM dbo.NhanVien ORDER BY MaNV", conn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(new UserInfo(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4)));
        return list;
    }

    // Trả về MaNV. Id = null: tạo mới. Id có giá trị: sửa; Password rỗng = giữ mật khẩu cũ
    public static async Task<int> SaveAsync(UserInfo actor, SaveUserRequest q)
    {
        var username = (q.Username ?? "").Trim();
        var fullName = (q.FullName ?? "").Trim();
        bool isNew = q.Id is null;
        bool hasPw = !string.IsNullOrEmpty(q.Password);

        if (!Regex.IsMatch(username, "^[A-Za-z0-9_.]{3,50}$"))
            throw new AppException("INVALID_INPUT", "Tên đăng nhập 3–50 ký tự: chữ không dấu, số, _ hoặc .");
        if (fullName.Length == 0 || fullName.Length > 100)
            throw new AppException("INVALID_INPUT", "Họ tên không được rỗng, tối đa 100 ký tự.");
        if (q.Role != "QUANLY" && q.Role != "THUNGAN")
            throw new AppException("INVALID_INPUT", "Vai trò không hợp lệ.");
        if ((isNew || hasPw) && (q.Password ?? "").Length < 6)
            throw new AppException("INVALID_INPUT", "Mật khẩu tối thiểu 6 ký tự.");
        if (!isNew && q.Id == actor.Id && (!q.Active || q.Role != "QUANLY"))
            throw new AppException("CANNOT_CHANGE_SELF", "Không thể khóa hoặc hạ quyền chính mình.");

        await using var conn = await Db.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (isNew)
            {
                var salt = PasswordHasher.NewSalt();
                await using var ins = new SqlCommand(
                    "INSERT dbo.NhanVien(TenDangNhap, Salt, MatKhauHash, HoTen, VaiTro, HoatDong) " +
                    "OUTPUT INSERTED.MaNV VALUES (@u, @s, @h, @n, @r, @a)", conn, tx)
                    .With("@u", SqlDbType.VarChar, username, 50)
                    .With("@s", SqlDbType.NVarChar, salt, 36)
                    .With("@h", SqlDbType.VarBinary, PasswordHasher.Hash(salt, q.Password!), 32)
                    .With("@n", SqlDbType.NVarChar, fullName, 100)
                    .With("@r", SqlDbType.VarChar, q.Role, 10)
                    .With("@a", SqlDbType.Bit, q.Active);
                int newId = (int)(await ins.ExecuteScalarAsync())!;
                await tx.CommitAsync();
                return newId;
            }

            if (!(q.Role == "QUANLY" && q.Active))
            {
                await using var chk = new SqlCommand(
                    "SELECT COUNT(*) FROM dbo.NhanVien WITH (UPDLOCK, HOLDLOCK) " +
                    "WHERE VaiTro = 'QUANLY' AND HoatDong = 1 AND MaNV <> @id", conn, tx)
                    .With("@id", SqlDbType.Int, q.Id);
                if ((int)(await chk.ExecuteScalarAsync())! == 0)
                    throw new AppException("LAST_MANAGER", "Phải còn ít nhất một quản lý đang hoạt động.");
            }

            var sql = "UPDATE dbo.NhanVien SET TenDangNhap=@u, HoTen=@n, VaiTro=@r, HoatDong=@a"
                    + (hasPw ? ", Salt=@s, MatKhauHash=@h" : "") + " WHERE MaNV=@id";
            await using var upd = new SqlCommand(sql, conn, tx)
                .With("@id", SqlDbType.Int, q.Id)
                .With("@u", SqlDbType.VarChar, username, 50)
                .With("@n", SqlDbType.NVarChar, fullName, 100)
                .With("@r", SqlDbType.VarChar, q.Role, 10)
                .With("@a", SqlDbType.Bit, q.Active);
            if (hasPw)
            {
                var salt = PasswordHasher.NewSalt();
                upd.With("@s", SqlDbType.NVarChar, salt, 36)
                   .With("@h", SqlDbType.VarBinary, PasswordHasher.Hash(salt, q.Password!), 32);
            }
            if (await upd.ExecuteNonQueryAsync() == 0)
                throw new AppException("NOT_FOUND", "Không tìm thấy nhân viên.");
            await tx.CommitAsync();
            return q.Id!.Value;
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            throw new AppException("USERNAME_EXISTS", "Tên đăng nhập đã tồn tại.");
        }
    }
}