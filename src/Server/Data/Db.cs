using System.Data;
using Microsoft.Data.SqlClient;

namespace Server.Data;

public static class Db
{
    public static string ConnectionString { get; set; } =
        Environment.GetEnvironmentVariable("LTM_DB")
        ?? "Server=localhost;Database=QuanLyBanHang;Integrated Security=true;TrustServerCertificate=true";

    public static async Task<SqlConnection> OpenAsync()
    {
        var conn = new SqlConnection(ConnectionString);
        try { await conn.OpenAsync(); return conn; }
        catch { await conn.DisposeAsync(); throw; }
    }

    public static SqlCommand With(this SqlCommand cmd, string name, SqlDbType type, object? value, int size = 0)
    {
        var p = size > 0 ? cmd.Parameters.Add(name, type, size) : cmd.Parameters.Add(name, type);
        p.Value = value ?? DBNull.Value;
        return cmd;
    }
}