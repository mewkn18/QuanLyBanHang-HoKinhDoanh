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
        public static string Host { get; set; } = "127.0.0.1";
        public static int Port { get; set; } = Protocol.DefaultPort;
        public static string Username { get; set; } = string.Empty;
        public static string Role { get; set; } = string.Empty;
    }
}
