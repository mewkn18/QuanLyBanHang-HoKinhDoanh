using System.IO;
using System.Text.Json;
using Common;
using Common.Networking;

namespace ClientPOS;

public partial class LoginForm : Form
{
    //Địa chỉ server POS kết nối tới: đọc từ server.txt cạnh file .exe (mặc định 127.0.0.1:5000).
    private static readonly (string Host, int Port, string Source) ServerInfo = ServerAddress.Load();
    private static readonly string ServerHost = ServerInfo.Host;
    private static readonly int ServerPort = ServerInfo.Port;

    //Chỉ ghi nhớ tên đăng nhập trên máy này, không lưu mật khẩu.
    private readonly string _usernameFile = Path.Combine(Application.LocalUserAppDataPath, "username.txt");

    //Các kiểu dữ liệu dùng để đọc thông tin xác thực và lỗi server trả về.
    private sealed record LoginData(string? Token, string? Role, string? FullName);
    private sealed record ErrorData(string? Message);

    public LoginForm()
    {
        InitializeComponent();
        AcceptButton = btnDangNhap;
        Text = "Đăng nhập - Quản lý bán hàng";
        chbGhiNhoMatKhau.Text = "Ghi nhớ tên đăng nhập";
        label5.Text = $"Server: {ServerHost}:{ServerPort}";
        txtMatKhau.UseSystemPasswordChar = true;

        //Hiện mật khẩu khi giữ icon mắt, che lại khi nhả chuột hoặc nhả nút.
        btnHienMatKhau.MouseDown += (_, _) => txtMatKhau.UseSystemPasswordChar = false;
        btnHienMatKhau.MouseUp += (_, _) => txtMatKhau.UseSystemPasswordChar = true;
        btnHienMatKhau.MouseLeave += (_, _) => txtMatKhau.UseSystemPasswordChar = true;
        btnHienMatKhau.LostFocus += (_, _) => txtMatKhau.UseSystemPasswordChar = true;
        btnDangNhap.Click += async (_, _) => await LoginAsync();

        //Khôi phục tên đăng nhập nếu người dùng đã chọn ghi nhớ ở lần trước.
        try
        {
            if (File.Exists(_usernameFile))
            {
                txtTenDangNhap.Text = File.ReadAllText(_usernameFile).Trim();
                chbGhiNhoMatKhau.Checked = txtTenDangNhap.Text.Length > 0;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            label5.Text = $"Không đọc được tên đăng nhập đã lưu: {ex.Message}";
        }
    }

    private async Task LoginAsync()
    {
        //Loại bỏ khoảng trắng thừa ở tên tài khoản và giữ nguyên mật khẩu người dùng nhập.
        string username = txtTenDangNhap.Text.Trim();
        string password = txtMatKhau.Text;
        if (username.Length == 0 || password.Length == 0)
        {
            MessageBox.Show("Vui lòng nhập tên đăng nhập và mật khẩu.", "Thiếu thông tin",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        btnDangNhap.Enabled = false;
        label5.Text = "Đang kết nối server...";
        NetworkClient? client = new();
        try
        {
            //NetworkClient quản lý kết nối, framing TCP, requestId, timeout và token phiên.
            bool connected = await client.ConnectAsync(ServerHost, ServerPort);
            if (!connected)
                throw new IOException($"Không kết nối được tới server {ServerHost}:{ServerPort}.");

            var reply = await client.SendRequestAsync(MessageTypes.Login, new { username, password });

            //Báo lỗi xác thực server trả về thay vì mở màn hình POS.
            if (reply.Type == MessageTypes.Error)
            {
                string reason = reply.GetData<ErrorData>()?.Message ?? "Server từ chối đăng nhập.";
                label5.Text = reason;
                MessageBox.Show(reason, "Đăng nhập thất bại", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (reply.Type != MessageTypes.LoginOk)
                throw new InvalidDataException($"Phản hồi không hợp lệ từ server: {reply.Type}");

            //Chỉ chấp nhận LOGIN_OK có token hợp lệ và đúng vai trò - Thu ngân.
            LoginData data = reply.GetData<LoginData>()
                ?? throw new InvalidDataException("Server không gửi thông tin tài khoản.");
            if (string.IsNullOrWhiteSpace(data.Token))
                throw new InvalidDataException("Phản hồi đăng nhập thiếu token.");
            if (data.Role != Roles.ThuNgan)
            {
                string roleName = data.Role == Roles.ChuHo ? "Chủ hộ" : data.Role ?? "không xác định";
                string reason = $"Tài khoản {roleName} không dùng được máy bán hàng. Hãy mở Client Quản lý.";
                label5.Text = reason;
                MessageBox.Show(reason, "Không đủ quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(client.Token))
                throw new InvalidDataException("NetworkClient không nhận được token phiên từ server.");

            string? preferenceWarning = SaveUsernamePreference(username);
            //Chuyển phiên NetworkClient đã xác thực sang POS, POS dùng lại chính kết nối này.
            NetworkClient authenticatedClient = client;
            client = null;
            label5.Text = preferenceWarning ?? "Đăng nhập thành công.";
            using POSForm pos = new(authenticatedClient, data.FullName ?? username);
            Hide();
            pos.ShowDialog(this);
            Show();
            Activate();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or
                                   InvalidOperationException or JsonException or TimeoutException)
        {
            label5.Text = $"Không thể đăng nhập: {ex.Message}";
            MessageBox.Show(label5.Text, "Lỗi kết nối", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            //Chỉ giữ NetworkClient khi đã chuyển phiên sang POS, mọi trường hợp lỗi đều giải phóng nó.
            client?.Dispose();
            btnDangNhap.Enabled = true;
        }
    }

    private string? SaveUsernamePreference(string username)
    {
        //Ghi/xóa tên đăng nhập tùy lựa chọn, lỗi lưu được trả về ở dạng thông báo mà không hủy đăng nhập.
        try
        {
            if (chbGhiNhoMatKhau.Checked)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_usernameFile)!);
                File.WriteAllText(_usernameFile, username);
            }
            else if (File.Exists(_usernameFile))
            {
                File.Delete(_usernameFile);
            }
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"Đăng nhập được nhưng không lưu được tùy chọn tên đăng nhập: {ex.Message}";
        }
    }
}
