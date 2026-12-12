using System.Net.Sockets;
using Common;
using Message = Common.Message;
namespace ClientManager;

/// <summary>
/// Form thử kết nối TẠM THỜI: nhập địa chỉ server, đăng nhập, xem phản hồi.
/// Mục đích: kiểm tra client nói chuyện được với server. Khi làm màn hình thật (theo bản thiết kế),
/// hãy thay form này và dùng lớp NetworkClient của Minh Cường thay cho đoạn TcpClient trực tiếp bên dưới.
/// </summary>
public class MainForm : Form
{
    private readonly TextBox _host = new() { Text = "127.0.0.1" };
    private readonly TextBox _port = new() { Text = Protocol.DefaultPort.ToString() };
    private readonly TextBox _user = new() { Text = "chuho" };
    private readonly TextBox _pass = new() { Text = "123456", UseSystemPasswordChar = true };
    private readonly Button _login = new() { Text = "Đăng nhập" };
    private readonly Button _ping = new() { Text = "Gửi PING", Enabled = false };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };

    private TcpClient? _tcp;
    private string? _token;

    public MainForm()
    {
        Text = "Client Quản lý - Đăng nhập (Q1)";
        ClientSize = new Size(460, 360);
        StartPosition = FormStartPosition.CenterScreen;

        int y = 15;
        void Row(string label, Control box)
        {
            Controls.Add(new Label { Text = label, Left = 15, Top = y + 3, Width = 110 });
            box.Left = 130; box.Top = y; box.Width = 300;
            Controls.Add(box);
            y += 32;
        }
        Row("Địa chỉ server:", _host);
        Row("Port:", _port);
        Row("Tên đăng nhập:", _user);
        Row("Mật khẩu:", _pass);

        _login.SetBounds(130, y, 120, 30);
        _ping.SetBounds(260, y, 120, 30);
        y += 40;
        _log.SetBounds(15, y, 415, 360 - y - 15);
        Controls.AddRange(new Control[] { _login, _ping, _log });

        _login.Click += async (_, _) => await DoLoginAsync();
        _ping.Click += async (_, _) => await DoPingAsync();
        AppSession.Client.PushMessageReceived += OnMainPushMessageReceived;
        
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        AppSession.Client.PushMessageReceived -= OnMainPushMessageReceived;
        _tcp?.Close();
        base.OnFormClosed(e);
    }

    private void OnMainPushMessageReceived(Message msg)
    {
        if (!string.Equals(msg.Type, "NEW_ORDER_NOTIFY", StringComparison.OrdinalIgnoreCase))
            return;

        if (!IsHandleCreated || IsDisposed)
            return;

        BeginInvoke(new Action(() =>
        {
            Log("Nhận sự kiện đẩy: NEW_ORDER_NOTIFY");
            MessageBox.Show(
                this,
                "Có đơn mới vừa được tạo từ Server!",
                "Có đơn mới",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }));
    }
    private void Log(string text) => _log.AppendText(text + Environment.NewLine);

    private async Task DoLoginAsync()
    {
        try
        {
            _tcp?.Close();
            _tcp = new TcpClient();
            await _tcp.ConnectAsync(_host.Text.Trim(), int.Parse(_port.Text));
            Log("Đã kết nối TCP.");

            var reply = await CallAsync(Message.Create(MessageTypes.Login, new { username = _user.Text, password = _pass.Text }));
            Log("Nhận: " + reply);
            if (reply.Type == MessageTypes.LoginOk)
            {
                _token = reply.Data?.GetProperty("token").GetString();
                string? role = reply.Data?.GetProperty("role").GetString();
                Log(role == Roles.ChuHo ? "Đăng nhập đúng vai trò." : $"Lưu ý: vai trò là {role}, không phải ChuHo.");
                _ping.Enabled = true;
            }
        }
        catch (Exception ex)
        {
            Log("Lỗi: " + ex.Message);
        }
    }

    private async Task DoPingAsync()
    {
        try
        {
            var reply = await CallAsync(Message.Create(MessageTypes.Ping, token: _token));
            Log("Nhận: " + reply);
        }
        catch (Exception ex)
        {
            Log("Lỗi: " + ex.Message);
        }
    }

    private async Task<Message> CallAsync(Message request)
    {
        if (_tcp == null) throw new InvalidOperationException("Chưa kết nối");
        request.RequestId = Guid.NewGuid().ToString("N")[..6];
        var stream = _tcp.GetStream();
        await FrameCodec.WriteAsync(stream, request);
        return await FrameCodec.ReadAsync(stream) ?? throw new IOException("Server đã đóng kết nối");
    }
}
