-- =====================================================================
-- CẬP NHẬT CSDL: KẾT CA (chạy được nhiều lần, không mất dữ liệu cũ)
--  1) HoaDon thêm cột PhuongThuc (CASH / TRANSFER / DEBT) để tách tiền mặt / chuyển khoản
--  2) Bảng KetCa lưu báo cáo kết ca giữa ngày / cuối ngày
-- Cách chạy: mở file trong SSMS -> F5 (CSDL QuanLyBanHang).
-- =====================================================================
USE QuanLyBanHang;
GO

IF COL_LENGTH('dbo.HoaDon', 'PhuongThuc') IS NULL
BEGIN
    ALTER TABLE dbo.HoaDon ADD PhuongThuc VARCHAR(10) NOT NULL
        CONSTRAINT DF_HoaDon_PhuongThuc DEFAULT 'CASH'
        CONSTRAINT CK_HoaDon_PhuongThuc CHECK (PhuongThuc IN ('CASH','TRANSFER','DEBT'));
END
GO

-- Hóa đơn cũ có nợ thì đánh dấu là ghi nợ
UPDATE dbo.HoaDon SET PhuongThuc = 'DEBT' WHERE ConNo > 0 AND PhuongThuc = 'CASH';
GO

IF OBJECT_ID('dbo.KetCa', 'U') IS NULL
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
END
GO
PRINT N'Đã cập nhật CSDL cho chức năng kết ca.';
