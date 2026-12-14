using System.Net;
using System.Net.Sockets;
using Common;
using Server;
Console.OutputEncoding = System.Text.Encoding.UTF8;

int port = args.Length > 0 && int.TryParse(args[0], out int p) ? p : Protocol.DefaultPort;

var sessions = new SessionManager();
var ctx = new ServerContext { Sessions = sessions };
var dispatcher = new MessageDispatcher(ctx);

await Server.Data.SchemaUpgrade.RunAsync();   // tự thêm cột PhuongThuc + bảng KetCa nếu CSDL còn bản cũ

var listener = new TcpListener(IPAddress.Any, port);
listener.Start();
Console.WriteLine($"Server đang lắng nghe tại port {port}. Nhấn Ctrl+C để dừng.");
// In các địa chỉ IPv4 trong LAN để ghi vào server.txt trên máy POS / máy quản lý khác.
try
{
    var lanIps = Dns.GetHostAddresses(Dns.GetHostName())
        .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
        .Select(a => $"{a}:{port}")
        .ToList();
    Console.WriteLine(lanIps.Count > 0
        ? "Máy khác trong LAN ghi vào server.txt một trong các địa chỉ: " + string.Join("  |  ", lanIps)
        : "Không tìm thấy địa chỉ LAN (máy chưa kết nối mạng?). Client trên máy này dùng 127.0.0.1.");
}
catch { /* không lấy được IP thì bỏ qua, server vẫn chạy */ }

while (true)
{
    TcpClient tcp = await listener.AcceptTcpClientAsync();
    // Mỗi client một tác vụ riêng, chạy song song với các client khác.
    _ = Task.Run(() => HandleClientAsync(tcp));
}

async Task HandleClientAsync(TcpClient tcp)
{
    var session = new ClientSession(tcp);
    sessions.Add(session);
    Console.WriteLine($"[+] {session.Endpoint} kết nối (đang có {sessions.Count} client)");
    try
    {
        while (true)
        {
            Message? request = await FrameCodec.ReadAsync(session.Stream);
            if (request == null) break;   // client đóng kết nối

            Message? response = await dispatcher.DispatchAsync(session, request);
            if (response != null) await session.SendAsync(response);
        }
    }
    catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or ObjectDisposedException)
    {
        Console.WriteLine($"[!] {session.Endpoint}: {ex.Message}");
    }
    finally
    {
        sessions.Remove(session);
        session.Close();
        Console.WriteLine($"[-] {session.Endpoint} ngắt kết nối (còn {sessions.Count} client)");
    }
}
