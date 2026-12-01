using System.Net;
using System.Net.Sockets;
using Common;
using Server;
Console.OutputEncoding = System.Text.Encoding.UTF8;

int port = args.Length > 0 && int.TryParse(args[0], out int p) ? p : Protocol.DefaultPort;

var sessions = new SessionManager();
var ctx = new ServerContext { Sessions = sessions };
var dispatcher = new MessageDispatcher(ctx);

var listener = new TcpListener(IPAddress.Any, port);
listener.Start();
Console.WriteLine($"Server đang lắng nghe tại port {port}. Nhấn Ctrl+C để dừng.");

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
