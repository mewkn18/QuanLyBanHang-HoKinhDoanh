using System.Net.Sockets;
using System.Text.Json;
using Common;
using ProtocolMessage = Common.Message;

namespace ClientPOS;

public partial class LoginForm : Form
{
    //Địa chỉ server POS kết nối tới, cổng mặc định được khai báo dùng chung trong Common.
    private const string ServerHost = "127.0.0.1";
    private const int ServerPort = Protocol.DefaultPort;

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
        label5.Text = "Server: 127.0.0.1:5000";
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
        //Loại bỏ khoảng trắng thừa ở tên tài khoản, giữ nguyên mật khẩu người dùng nhập.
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
        TcpClient? client = new();
        try
        {
            //ClientPOS gửi yêu cầu LOGIN theo giao thức chung, không kết nối database trực tiếp.
            await client.ConnectAsync(ServerHost, ServerPort);
            var request = ProtocolMessage.Create(MessageTypes.Login, new { username, password });
            request.RequestId = Guid.NewGuid().ToString("N");
            NetworkStream stream = client.GetStream();
            await FrameCodec.WriteAsync(stream, request);
            ProtocolMessage reply = await FrameCodec.ReadAsync(stream)
                ?? throw new IOException("Server đã đóng kết nối trước khi phản hồi.");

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
                string reason = $"Tài khoản có vai trò '{data.Role}', không có quyền sử dụng POS.";
                label5.Text = reason;
                MessageBox.Show(reason, "Không đủ quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string? preferenceWarning = SaveUsernamePreference(username);
            //Giữ kết nối TCP đã đăng nhập và chuyển token sang POS để dùng cho phiên làm việc.
            TcpClient authenticatedClient = client;
            client = null;
            label5.Text = preferenceWarning ?? "Đăng nhập thành công.";
            using POSForm pos = new(authenticatedClient, data.Token, data.FullName ?? username);
            Hide();
            pos.ShowDialog(this);
            Show();
            Activate();
        }
        catch (Exception ex) when (ex is SocketException or IOException or InvalidDataException or
                                   InvalidOperationException or JsonException)
        {
            label5.Text = $"Không thể đăng nhập: {ex.Message}";
            MessageBox.Show(label5.Text, "Lỗi kết nối", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            //Kết nối chỉ được giữ lại khi chuyển sang POS, các trường hợp khác thì đóng socket.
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
