using System;
using System.IO;

namespace Common.Networking;

/// <summary>
/// Địa chỉ server mà client kết nối tới, để chạy demo trên nhiều máy trong LAN.
/// Thứ tự ưu tiên:
///   1. Biến môi trường QLBH_SERVER, ví dụ "192.168.1.5" hoặc "192.168.1.5:5000"
///   2. File server.txt nằm cạnh file .exe của client (cùng định dạng, dòng đầu tiên không bắt đầu bằng #)
///   3. Mặc định 127.0.0.1:5000 (server chạy trên chính máy này)
/// </summary>
public static class ServerAddress
{
    public const string FileName = "server.txt";
    public const string EnvVar = "QLBH_SERVER";

    /// <summary>Đọc địa chỉ server. Không bao giờ ném lỗi: sai định dạng thì dùng mặc định.</summary>
    public static (string Host, int Port, string Source) Load()
    {
        string? env = Environment.GetEnvironmentVariable(EnvVar);
        if (TryParse(env, out var h, out var p))
            return (h, p, $"biến môi trường {EnvVar}");

        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, FileName);
            if (File.Exists(path))
            {
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith('#')) continue;
                    if (TryParse(line, out h, out p)) return (h, p, FileName);
                    break;
                }
            }
        }
        catch
        {
            // Không đọc được file thì dùng mặc định.
        }

        return ("127.0.0.1", Protocol.DefaultPort, "mặc định");
    }

    /// <summary>Nhận "host" hoặc "host:port".</summary>
    public static bool TryParse(string? text, out string host, out int port)
    {
        host = "";
        port = Protocol.DefaultPort;
        if (string.IsNullOrWhiteSpace(text)) return false;

        text = text.Trim();
        int colon = text.LastIndexOf(':');
        if (colon > 0)
        {
            if (!int.TryParse(text[(colon + 1)..], out port) || port < 1 || port > 65535) return false;
            text = text[..colon].Trim();
        }
        if (text.Length == 0 || text.Contains(' ')) return false;
        host = text;
        return true;
    }
}
