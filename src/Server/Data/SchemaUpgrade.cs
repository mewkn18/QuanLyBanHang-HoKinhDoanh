using Microsoft.Data.SqlClient;

namespace Server.Data;

/// <summary>
/// Tự cập nhật CSDL khi server khởi động (giống Database/capnhat_ketca.sql, chạy nhiều lần không sao):
///  - HoaDon thêm cột PhuongThuc (CASH / TRANSFER / DEBT)
///  - Tạo bảng KetCa cho chức năng kết ca
/// </summary>
public static class SchemaUpgrade
{
    private static readonly string[] Steps =
    {
        @"IF COL_LENGTH('dbo.HoaDon', 'PhuongThuc') IS NULL
          ALTER TABLE dbo.HoaDon ADD PhuongThuc VARCHAR(10) NOT NULL
              CONSTRAINT DF_HoaDon_PhuongThuc DEFAULT 'CASH'
              CONSTRAINT CK_HoaDon_PhuongThuc CHECK (PhuongThuc IN ('CASH','TRANSFER','DEBT'));",
        @"UPDATE dbo.HoaDon SET PhuongThuc = 'DEBT' WHERE ConNo > 0 AND PhuongThuc = 'CASH';",
        @"IF OBJECT_ID('dbo.KetCa', 'U') IS NULL
          BEGIN
            CREATE TABLE dbo.KetCa (
                MaCa          INT IDENTITY(1,1) CONSTRAINT PK_KetCa PRIMARY KEY,
                MaNV          INT           NOT NULL CONSTRAINT FK_KetCa_NhanVien REFERENCES dbo.NhanVien(MaNV),
                LoaiCa        VARCHAR(10)   NOT NULL CONSTRAINT CK_KetCa_LoaiCa CHECK (LoaiCa IN ('GIUA_NGAY','CUOI_NGAY')),
                BatDau        DATETIME2(0)  NOT NULL,
                KetThuc       DATETIME2(0)  NOT NULL CONSTRAINT DF_KetCa_KetThuc DEFAULT SYSDATETIME(),
                SoDon         INT           NOT NULL,
                DoanhThu      DECIMAL(18,0) NOT NULL,
                TienMat       DECIMAL(18,0) NOT NULL,
                ChuyenKhoan   DECIMAL(18,0) NOT NULL,
                GhiNo         DECIMAL(18,0) NOT NULL,
                TienDauCa     DECIMAL(18,0) NOT NULL,
                TienKetDuKien DECIMAL(18,0) NOT NULL,
                TienKetThucTe DECIMAL(18,0) NOT NULL,
                ChenhLech AS (TienKetThucTe - TienKetDuKien) PERSISTED,
                GhiChu        NVARCHAR(200) NULL
            );
            CREATE INDEX IX_KetCa_KetThuc ON dbo.KetCa(KetThuc);
          END",
    };

    public static async Task RunAsync()
    {
        try
        {
            await using var conn = await Db.OpenAsync();
            foreach (string sql in Steps)
            {
                await using var cmd = new SqlCommand(sql, conn);
                await cmd.ExecuteNonQueryAsync();
            }
            Console.WriteLine("CSDL: đã kiểm tra/cập nhật cột PhuongThuc và bảng KetCa.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("CSDL: KHÔNG tự cập nhật được (" + ex.Message + "). Hãy chạy Database/capnhat_ketca.sql trong SSMS.");
        }
    }
}
