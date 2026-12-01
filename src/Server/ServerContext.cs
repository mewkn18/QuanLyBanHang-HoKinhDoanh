namespace Server;

/// <summary>Những thứ dùng chung mà handler cần: bảng session (để đẩy thông báo), sau này thêm kết nối CSDL.</summary>
public sealed class ServerContext
{
    public required SessionManager Sessions { get; init; }
    // TODO(Cao Tài): thêm chuỗi kết nối hoặc lớp Data Access ở đây khi có CSDL.
}
