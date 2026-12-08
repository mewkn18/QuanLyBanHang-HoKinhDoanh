# QuanLyBanHang – hướng dẫn cho lập trình

Ứng dụng quản lý bán hàng cho hộ kinh doanh (môn Lập trình mạng căn bản, NT106.R14).
Kiến trúc: hai client WinForms + một server C# console + SQL Server, nói chuyện qua TCP port 5000.

## Cấu trúc

```
QuanLyBanHang.sln
src/
  Common/         Thư viện dùng chung: Message, MessageTypes, FrameCodec (Minh Cường quản lý)
  Server/         Server console: Listener, Session, Dispatcher, Handlers/
  ClientPOS/      WinForms cho Thu ngân (Hoàng Đức)
  ClientManager/  WinForms cho Chủ hộ (Khánh Duy)
docs/             Tài liệu giữa kì (đã có sẵn trên repo)
```

Yêu cầu: Visual Studio 2022 (workload ".NET desktop development") hoặc .NET 8 SDK.

## Chạy thử (kiểm tra bộ khung)

1. Mở `QuanLyBanHang.sln` bằng Visual Studio.
2. Chuột phải solution → Configure Startup Projects → Multiple startup projects → đặt `Server`, `ClientPOS`, `ClientManager` đều là **Start**.
3. Nhấn F5. Server in "đang lắng nghe tại port 5000". Ở mỗi client bấm **Đăng nhập** (địa chỉ 127.0.0.1, port 5000).
4. Chạy `Database/database.sql` trong SSMS trước (tạo CSDL `QuanLyBanHang` + dữ liệu mẫu). Tài khoản thử: `quanly / Quanly@123` (Chủ hộ), `thungan1 / Thungan@123` (Thu ngân). Đổi máy chủ SQL: đặt biến môi trường `LTM_DB` thành chuỗi kết nối.
5. Bấm **Gửi PING** sẽ nhận PONG. Mở hai client cùng lúc để thấy server nhận nhiều kết nối.

Hoặc chạy server bằng dòng lệnh: `dotnet run --project src/Server` (đổi port: thêm số port ở cuối).

## Gói tin

Một gói = 4 byte độ dài N (big-endian) + N byte JSON UTF-8:

```json
{ "type": "LOGIN", "requestId": "a1b2c3", "token": null, "data": { "username": "nva", "password": "123456" } }
```

- Tên message nằm trong `Common/Protocol.cs` (`MessageTypes`). Không viết chuỗi tên message trực tiếp trong code.
- Đọc/ghi gói tin chỉ dùng `FrameCodec.ReadAsync / WriteAsync`.
- Server phản hồi cùng `requestId` với yêu cầu. Lỗi trả `ERROR` với `data = { code, message }`.
- Đổi hoặc thêm trường trong message: nhắn cả nhóm trước khi sửa code.

## Thêm một chức năng trên server (không phải sửa file của người khác)

Tạo một file mới trong `src/Server/Handlers/`, ví dụ:

```csharp
using Common;
namespace Server.Handlers;

public sealed class GetProductsHandler : IMessageHandler
{
    public string Type => MessageTypes.GetProducts;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        // đọc request.GetData<...>(), truy vấn CSDL, rồi trả về phản hồi
        return Message.Create(MessageTypes.ProductList, new { items = new object[0] });
    }
}
```

Server tự tìm thấy handler khi khởi động. Mặc định handler yêu cầu đã đăng nhập; hạn chế theo vai trò bằng
`public string[]? AllowedRoles => new[] { Roles.ChuHo };`. Đẩy thông báo cho client khác:
`await ctx.Sessions.BroadcastAsync(Message.Create(MessageTypes.StockUpdated, new { productId, newQty }));`

## Phân việc (xem file kế hoạch)

| Người | Thư mục / việc |
|---|---|
| Thắng | `Server/` lõi, `CREATE_ORDER` + đẩy thông báo, tích hợp |
| Cao Tài | CSDL, `LOGIN` (thay tài khoản cứng bằng SQL), `GET_REPORT`, `SAVE_USER`, công nợ |
| Hoàng Đức | `ClientPOS/` |
| Khánh Duy | `ClientManager/`, handler sản phẩm và kho |
| Minh Cường | `Common/`, lớp `NetworkClient` dùng chung cho hai client, kiểm thử |

## Quy tắc Git

- Mỗi người một nhánh `feature/<tên>`; gộp vào `main` khi phần đó build được. Luôn `git pull` `main` trước khi đẩy.
- Chỉ Thắng sửa `.sln` và `.csproj`. Mỗi người chỉ sửa trong thư mục của mình.
- Đổi gì trong `Common/` thì báo Minh Cường.
