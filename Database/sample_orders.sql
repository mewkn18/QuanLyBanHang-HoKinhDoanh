USE QuanLyBanHang;
GO
DECLARE @id INT;

INSERT dbo.HoaDon(MaNV,MaKH,NgayLap,TongTien,DaTra) VALUES (3,NULL,DATEADD(DAY,-3,SYSDATETIME()),60500,60500);
SET @id = SCOPE_IDENTITY();
INSERT dbo.ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES (@id,1,6,5000),(@id,2,3,4500),(@id,3,2,8500);

INSERT dbo.HoaDon(MaNV,MaKH,NgayLap,TongTien,DaTra) VALUES (4,3,DATEADD(DAY,-3,SYSDATETIME()),80000,30000);
SET @id = SCOPE_IDENTITY();
INSERT dbo.ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES (@id,6,2,23000),(@id,7,1,34000);

INSERT dbo.HoaDon(MaNV,MaKH,NgayLap,TongTien,DaTra) VALUES (3,NULL,DATEADD(DAY,-4,SYSDATETIME()),125000,125000);
SET @id = SCOPE_IDENTITY();
INSERT dbo.ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES (@id,9,10,10000),(@id,1,5,5000);

INSERT dbo.HoaDon(MaNV,MaKH,NgayLap,TongTien,DaTra) VALUES (4,4,DATEADD(DAY,-5,SYSDATETIME()),93000,93000);
SET @id = SCOPE_IDENTITY();
INSERT dbo.ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES (@id,4,1,48000),(@id,2,10,4500);

INSERT dbo.HoaDon(MaNV,MaKH,NgayLap,TongTien,DaTra) VALUES (3,1,DATEADD(DAY,-6,SYSDATETIME()),130000,80000);
SET @id = SCOPE_IDENTITY();
INSERT dbo.ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES (@id,5,1,110000),(@id,9,2,10000);

INSERT dbo.HoaDon(MaNV,MaKH,NgayLap,TongTien,DaTra) VALUES (3,NULL,DATEADD(DAY,-1,SYSDATETIME()),71000,71000);
SET @id = SCOPE_IDENTITY();
INSERT dbo.ChiTietHoaDon(MaHD,MaSP,SoLuong,DonGia) VALUES (@id,3,6,8500),(@id,1,4,5000);

UPDATE s SET TonKho = s.TonKho - x.SL
FROM dbo.SanPham s
JOIN (SELECT ct.MaSP, SUM(ct.SoLuong) AS SL FROM dbo.ChiTietHoaDon ct WHERE ct.MaHD > 3 GROUP BY ct.MaSP) x
  ON x.MaSP = s.MaSP;
GO

SELECT COUNT(*) AS SoHD, SUM(TongTien) AS DoanhThu, SUM(DaTra) AS DaTra, SUM(ConNo) AS NoPhatSinh FROM dbo.HoaDon;
SELECT * FROM dbo.vw_CongNoKhach WHERE CongNo > 0;