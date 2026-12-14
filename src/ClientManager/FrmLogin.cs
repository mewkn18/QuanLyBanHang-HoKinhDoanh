using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common; 
using Common.Networking;

namespace ClientManager
{
    public partial class FrmLogin : Form
    {
        private readonly bool _useMock = false;

        public string LoggedInUsername { get; private set; } = string.Empty;
        public string LoggedInRole { get; private set; } = string.Empty;
        public FrmLogin()
        {
            InitializeComponent();
        }
        private void chkShowPass_CheckedChanged(object sender, EventArgs e)
        {
            txtPassword.PasswordChar = chkShowPass.Checked ? '\0' : '●';
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            lblStatus.Text = string.Empty;
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                lblStatus.Text = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.";
                return;
            }

            btnLogin.Enabled = false;
            btnLogin.Text = "ĐANG XÁC THỰC...";

            try
            {
                var result = _useMock
                    ? await MockLoginAsync(username, password)
                    : await SendLoginToServerAsync(username, password);

                if (!result.Success)
                {
                    lblStatus.Text = result.ErrorMessage;
                    return;
                }

                string role = result.Role ?? string.Empty;
                bool isAllowedRole =
                    role.Equals(Roles.ChuHo, StringComparison.OrdinalIgnoreCase) ||
                    role.Equals("ChuHo", StringComparison.OrdinalIgnoreCase) ||
                    role.Equals("Manager", StringComparison.OrdinalIgnoreCase) ||
                    role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
                if (!isAllowedRole)
                {
                    lblStatus.Text = "Tài khoản không có quyền truy cập Client Quản lý.";
                    return;
                }

                LoggedInUsername = username;
                LoggedInRole = result.Role;

                // Bỏ hộp thoại "Đăng nhập thành công" để vào thẳng màn hình chính (dashboard đã chào tên người dùng).

                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Lỗi kết nối Server: " + ex.Message;
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "ĐĂNG NHẬP";
            }
            
        }

        private async Task<(bool Success, string Role, string ErrorMessage)> MockLoginAsync(string user, string pass)
        {
            await Task.Delay(250);
            if (user == "admin" && pass == "123")
                return (true, "Manager", string.Empty);

            if (user == "staff" && pass == "123")
                return (true, "Cashier", string.Empty);

            return (false, string.Empty, "Sai tài khoản hoặc mật khẩu (test: admin / 123).");
        }

        private async Task<(bool Success, string Role, string ErrorMessage)> SendLoginToServerAsync(string user, string pass)
        {
            if (!AppSession.Client.IsConnected)
            {
                bool connected = await AppSession.Client.ConnectAsync(AppSession.Host, AppSession.Port);
                if (!connected)
                    return (false, string.Empty, $"Không kết nối được tới Server {AppSession.Host}:{AppSession.Port}.");
            }

            Common.Message resp = await AppSession.Client.SendRequestAsync(
               MessageTypes.Login,
                new { username = user, password = pass });

            if (resp.Type == MessageTypes.Error ||
                !string.Equals(resp.Type, MessageTypes.LoginOk, StringComparison.OrdinalIgnoreCase))
            {
                string err = "Sai tài khoản hoặc mật khẩu.";
                if (resp.Data is { ValueKind: System.Text.Json.JsonValueKind.Object } obj &&
                    obj.TryGetProperty("message", out var m) &&
                    m.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    err = m.GetString() ?? err;
                }
                return (false, string.Empty, err);
            }

            string role = "Manager";
            if (resp.Data is { ValueKind: System.Text.Json.JsonValueKind.Object } dataObj)
            {
                foreach (var prop in dataObj.EnumerateObject())
                {
                    if (prop.Name.Equals("role", StringComparison.OrdinalIgnoreCase) &&
                        prop.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        role = prop.Value.GetString() ?? "Manager";
                        break;
                    }
                }
            }

            AppSession.Username = user;
            AppSession.Role = role;
            if (resp.Data is { ValueKind: System.Text.Json.JsonValueKind.Object } d2 &&
                d2.TryGetProperty("fullName", out var fn) && fn.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                AppSession.FullName = fn.GetString() ?? string.Empty;
            }
            return (true, role, string.Empty);
        }
    }
}

