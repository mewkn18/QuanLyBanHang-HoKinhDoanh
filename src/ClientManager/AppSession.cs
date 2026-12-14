using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Common;
using Common.Networking;

namespace ClientManager
{
    public static class AppSession
    {
        public static NetworkClient Client { get; } = new NetworkClient();
        // Địa chỉ server: đọc từ server.txt cạnh file .exe (mặc định 127.0.0.1:5000).
        private static readonly (string Host, int Port, string Source) ServerInfo = ServerAddress.Load();
        public static string Host { get; set; } = ServerInfo.Host;
        public static int Port { get; set; } = ServerInfo.Port;
        public static string Username { get; set; } = string.Empty;
        public static string FullName { get; set; } = string.Empty;
        public static string Role { get; set; } = string.Empty;
    }
}
