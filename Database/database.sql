USE master;
GO
IF DB_ID(N'QuanLyBanHang') IS NOT NULL
BEGIN
    ALTER DATABASE QuanLyBanHang SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE QuanLyBanHang;
END
GO
CREATE DATABASE QuanLyBanHang COLLATE Vietnamese_CI_AS;
GO
USE QuanLyBanHang;
GO

CREATE TABLE dbo.NhanVien (
    MaNV        INT IDENTITY(1,1) CONSTRAINT PK_NhanVien PRIMARY KEY,
    TenDangNhap VARCHAR(50)    NOT NULL CONSTRAINT UQ_NhanVien_TenDangNhap UNIQUE,
    Salt        NVARCHAR(36)   NOT NULL,
    MatKhauHash VARBINARY(32)  NOT NULL,
    HoTen       NVARCHAR(100)  NOT NULL,
    VaiTro      VARCHAR(10)    NOT NULL CONSTRAINT CK_NhanVien_VaiTro CHECK (VaiTro IN ('QUANLY','THUNGAN')),
    HoatDong    BIT            NOT NULL CONSTRAINT DF_NhanVien_HoatDong DEFAULT 1,
    NgayTao     DATETIME2(0)   NOT NULL CONSTRAINT DF_NhanVien_NgayTao DEFAULT SYSDATETIME()
);

CREATE TABLE dbo.KhachHang (
    MaKH    INT IDENTITY(1,1) CONSTRAINT PK_KhachHang PRIMARY KEY,
    TenKH   NVARCHAR(100) NOT NULL,
    SDT     VARCHAR(15)   NULL,
    DiaChi  NVARCHAR(200) NULL
);
CREATE UNIQUE INDEX UX_KhachHang_SDT ON dbo.KhachHang(SDT) WHERE SDT IS NOT NULL;

CREATE TABLE dbo.SanPham (
    MaSP         INT IDENTITY(1,1) CONSTRAINT PK_SanPham PRIMARY KEY,
    MaVach       VARCHAR(30)    NULL,
    TenSP        NVARCHAR(150)  NOT NULL,
    DonViTinh    NVARCHAR(20)   NOT NULL,
    GiaNhap      DECIMAL(18,0)  NOT NULL CONSTRAINT CK_SanPham_GiaNhap CHECK (GiaNhap >= 0),
    GiaBan       DECIMAL(18,0)  NOT NULL CONSTRAINT CK_SanPham_GiaBan  CHECK (GiaBan  >= 0),
    TonKho       INT            NOT NULL CONSTRAINT DF_SanPham_TonKho DEFAULT 0 CONSTRAINT CK_SanPham_TonKho CHECK (TonKho >= 0),
    TonToiThieu  INT            NOT NULL CONSTRAINT DF_SanPham_TonToiThieu DEFAULT 5 CONSTRAINT CK_SanPham_TonToiThieu CHECK (TonToiThieu >= 0),
    NgungBan     BIT            NOT NULL CONSTRAINT DF_SanPham_NgungBan DEFAULT 0
);
CREATE UNIQUE INDEX UX_SanPham_MaVach ON dbo.SanPham(MaVach) WHERE MaVach IS NOT NULL;

CREATE TABLE dbo.NhapKho (
    MaPN     INT IDENTITY(1,1) CONSTRAINT PK_NhapKho PRIMARY KEY,
    MaSP     INT           NOT NULL CONSTRAINT FK_NhapKho_SanPham  REFERENCES dbo.SanPham(MaSP),
    MaNV     INT           NOT NULL CONSTRAINT FK_NhapKho_NhanVien REFERENCES dbo.NhanVien(MaNV),
    SoLuong  INT           NOT NULL CONSTRAINT CK_NhapKho_SoLuong CHECK (SoLuong > 0),
    GiaNhap  DECIMAL(18,0) NOT NULL CONSTRAINT CK_NhapKho_GiaNhap CHECK (GiaNhap >= 0),
    NgayNhap DATETIME2(0)  NOT NULL CONSTRAINT DF_NhapKho_NgayNhap DEFAULT SYSDATETIME(),
    GhiChu   NVARCHAR(200) NULL
);

CREATE TABLE dbo.HoaDon (
    MaHD     INT IDENTITY(1,1) CONSTRAINT PK_HoaDon PRIMARY KEY,
    MaNV     INT           NOT NULL CONSTRAINT FK_HoaDon_NhanVien  REFERENCES dbo.NhanVien(MaNV),
    MaKH     INT           NULL     CONSTRAINT FK_HoaDon_KhachHang REFERENCES dbo.KhachHang(MaKH),
    NgayLap  DATETIME2(0)  NOT NULL CONSTRAINT DF_HoaDon_NgayLap DEFAULT SYSDATETIME(),
    TongTien DECIMAL(18,0) NOT NULL CONSTRAINT CK_HoaDon_TongTien CHECK (TongTien >= 0),
    DaTra    DECIMAL(18,0) NOT NULL CONSTRAINT CK_HoaDon_DaTra    CHECK (DaTra >= 0),
    ConNo AS (TongTien - DaTra) PERSISTED,
    CONSTRAINT CK_HoaDon_DaTraKhongVuot CHECK (DaTra <= TongTien),
    CONSTRAINT CK_HoaDon_NoPhaiCoKhach  CHECK (DaTra = TongTien OR MaKH IS NOT NULL)
);
CREATE INDEX IX_HoaDon_NgayLap ON dbo.HoaDon(NgayLap) INCLUDE (TongTien, DaTra, MaKH);
CREATE INDEX IX_HoaDon_MaKH    ON dbo.HoaDon(MaKH);

CREATE TABLE dbo.ChiTietHoaDon (
    MaHD    INT           NOT NULL CONSTRAINT FK_CTHD_HoaDon  REFERENCES dbo.HoaDon(MaHD),
    MaSP    INT           NOT NULL CONSTRAINT FK_CTHD_SanPham REFERENCES dbo.SanPham(MaSP),
    SoLuong INT           NOT NULL CONSTRAINT CK_CTHD_SoLuong CHECK (SoLuong > 0),
    DonGia  DECIMAL(18,0) NOT NULL CONSTRAINT CK_CTHD_DonGia  CHECK (DonGia >= 0),
    ThanhTien AS (SoLuong * DonGia) PERSISTED,
    CONSTRAINT PK_CTHD PRIMARY KEY (MaHD, MaSP)
);
CREATE INDEX IX_CTHD_MaSP ON dbo.ChiTietHoaDon(MaSP);

CREATE TABLE dbo.PhieuThuNo (
    MaPT    INT IDENTITY(1,1) CONSTRAINT PK_PhieuThuNo PRIMARY KEY,
    MaKH    INT           NOT NULL CONSTRAINT FK_PhieuThuNo_KhachHang REFERENCES dbo.KhachHang(MaKH),
    MaNV    INT           NOT NULL CONSTRAINT FK_PhieuThuNo_NhanVien  REFERENCES dbo.NhanVien(MaNV),
    SoTien  DECIMAL(18,0) NOT NULL CONSTRAINT CK_PhieuThuNo_SoTien CHECK (SoTien > 0),
    NgayThu DATETIME2(0)  NOT NULL CONSTRAINT DF_PhieuThuNo_NgayThu DEFAULT SYSDATETIME(),
    GhiChu  NVARCHAR(200) NULL
);
CREATE INDEX IX_PhieuThuNo_MaKH   ON dbo.PhieuThuNo(MaKH);
CREATE INDEX IX_PhieuThuNo_NgayThu ON dbo.PhieuThuNo(NgayThu);

CREATE TABLE dbo.NhatKyDangNhap (
    MaNK        BIGINT IDENTITY(1,1) CONSTRAINT PK_NhatKyDangNhap PRIMARY KEY,
    MaNV        INT          NULL CONSTRAINT FK_NhatKy_NhanVien REFERENCES dbo.NhanVien(MaNV),
    TenDangNhap VARCHAR(50)  NOT NULL,
    HanhDong    VARCHAR(12)  NOT NULL CONSTRAINT CK_NhatKy_HanhDong CHECK (HanhDong IN ('LOGIN_OK','LOGIN_FAIL','LOGOUT')),
    ThoiGian    DATETIME2(0) NOT NULL CONSTRAINT DF_NhatKy_ThoiGian DEFAULT SYSDATETIME(),
    DiaChiIP    VARCHAR(45)  NULL
);
GO

CREATE VIEW dbo.vw_CongNoKhach AS
SELECT k.MaKH, k.TenKH, k.SDT,
       ISNULL(h.TongGhiNo, 0) AS TongGhiNo,
       ISNULL(p.TongDaThu, 0) AS TongDaThu,
       ISNULL(h.TongGhiNo, 0) - ISNULL(p.TongDaThu, 0) AS CongNo
FROM dbo.KhachHang k
OUTER APPLY (SELECT SUM(ConNo)  AS TongGhiNo FROM dbo.HoaDon     WHERE MaKH = k.MaKH) h
OUTER APPLY (SELECT SUM(SoTien) AS TongDaThu FROM dbo.PhieuThuNo WHERE MaKH = k.MaKH) p;
GO

-- Mật khẩu: admin=Admin@123, quanly=Quanly@123, thungan1/thungan2=Thungan@123
DECLARE @salt NVARCHAR(36);
SET @salt = CONVERT(NVARCHAR(36), NEWID());
INSERT dbo.NhanVien(TenDangNhap, Salt, MatKhauHash, HoTen, VaiTro)
VALUES ('admin', @salt, HASHBYTES('SHA2_256', @salt + N'Admin@123'), N'Quản trị viên', 'QUANLY');
SET @salt = CONVERT(NVARCHAR(36), NEWID());
INSERT dbo.NhanVien(TenDangNhap, Salt, MatKhauHash, HoTen, VaiTro)
VALUES ('quanly', @salt, HASHBYTES('SHA2_256', @salt + N'Quanly@123'), N'Nguyễn Văn Quản', 'QUANLY');
SET @salt = CONVERT(NVARCHAR(36), NEWID());
INSERT dbo.NhanVien(TenDangNhap, Salt, MatKhauHash, HoTen, VaiTro)
VALUES ('thungan1', @salt, HASHBYTES('SHA2_256', @salt + N'Thungan@123'), N'Trần Thị Thu', 'THUNGAN');
SET @salt = CONVERT(NVARCHAR(36), NEWID());
INSERT dbo.NhanVien(TenDangNhap, Salt, MatKhauHash, HoTen, VaiTro)
VALUES ('thungan2', @salt, HASHBYTES('SHA2_256', @salt + N'Thungan@123'), N'Lê Văn Ngân', 'THUNGAN');

INSERT dbo.KhachHang(TenKH, SDT, DiaChi) VALUES
 (N'Nguyễn Thị Lan', '0901000001', N'12 Lê Lợi, Q1'),
 (N'Phạm Văn Hùng', '0901000002', N'45 Trần Hưng Đạo, Q5'),
 (N'Tiệm tạp hóa Bà Sau', '0901000003', N'Chợ Bến Thành'),
 (N'Hoàng Minh Tuấn', NULL, NULL);

INSERT dbo.SanPham(MaVach, TenSP, DonViTinh, GiaNhap, GiaBan, TonKho, TonToiThieu) VALUES
 ('8934000001', N'Nước suối 500ml',        N'chai', 3000,   5000,   100, 20),
 ('8934000002', N'Mì gói tôm chua cay',     N'gói',  3200,   4500,   200, 30),
 ('8934000003', N'Sữa tươi 180ml',          N'hộp',  6500,   8500,   80,  20),
 ('8934000004', N'Dầu ăn 1 lít',          N'chai', 42000,  48000,  30,  5),
 ('8934000005', N'Gạo ST25 5kg',            N'túi',  95000,  110000, 20,  5),
 ('8934000006', N'Đường trắng 1kg',         N'gói',  18000,  23000,  40,  10),
 ('8934000007', N'Nước mắm 500ml',         N'chai', 28000,  34000,  25,  5),
 ('8934000008', N'Bánh quy hộp',          N'hộp',  12000,  16000,  3,   5),
 ('8934000009', N'Nước ngọt lon 330ml',    N'lon',  7000,   10000,  120, 24),
 ('8934000010', N'Bột giặt 3kg',           N'túi',  120000, 145000, 4,   5);

INSERT dbo.HoaDon(MaNV, MaKH, NgayLap, TongTien, DaTra) VALUES
 (3, NULL, DATEADD(DAY, -2, SYSDATETIME()), 29000,  29000),
 (4, 1,    DATEADD(DAY, -1, SYSDATETIME()), 206000, 100000),
 (3, 2,    SYSDATETIME(),                   64000,  0);

INSERT dbo.ChiTietHoaDon(MaHD, MaSP, SoLuong, DonGia) VALUES
 (1, 1, 4, 5000), (1, 2, 2, 4500),
 (2, 5, 1, 110000), (2, 4, 2, 48000),
 (3, 9, 3, 10000), (3, 7, 1, 34000);

UPDATE s SET TonKho = s.TonKho - x.SL
FROM dbo.SanPham s
JOIN (SELECT MaSP, SUM(SoLuong) AS SL FROM dbo.ChiTietHoaDon GROUP BY MaSP) x ON x.MaSP = s.MaSP;

INSERT dbo.PhieuThuNo(MaKH, MaNV, SoTien, GhiChu) VALUES (1, 3, 50000, N'Trả bớt lần 1');
GO

SELECT * FROM dbo.vw_CongNoKhach WHERE CongNo > 0;

-- ===== KẾT CA (giống Database/capnhat_ketca.sql) =====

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
