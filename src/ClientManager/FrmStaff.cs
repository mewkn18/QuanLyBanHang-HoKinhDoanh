using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common;
using Message = Common.Message;

namespace ClientManager;

/// <summary>
/// Q5 - Quản lý tài khoản nhân viên (F8).
///   GET_USERS -> USER_LIST { items: [ { id, username, fullName, role, active } ] }
///   SAVE_USER { id (null = thêm mới), username, fullName, role, password, active } -> SAVE_USER_OK { id }
///   Sửa tài khoản mà để trống mật khẩu = giữ mật khẩu cũ.
/// Form viết thuần bằng code (không có file Designer).
/// </summary>
public sealed class FrmStaff : Form
{
    private sealed record UserDto(int Id, string Username, string FullName, string Role, bool Active);
    private sealed record UserListDto(List<UserDto>? Items);
    private sealed record SaveOkDto(int Id);
    private sealed record ErrorDto(string? Code, string? Message);

    private sealed record RoleChoice(string Value, string Text)
    {
        public override string ToString() => Text;
    }

    private static readonly RoleChoice[] RoleChoices =
    {
        new(Roles.ThuNgan, "Thu ngân"),
        new(Roles.ChuHo, "Chủ hộ (quản lý)"),
    };

    private readonly DataGridView _grid = new()
    {
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
    };

    private readonly Label _lblMode = new() { Text = "Thêm nhân viên mới", Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
    private readonly TextBox _txtUsername = new();
    private readonly TextBox _txtFullName = new();
    private readonly ComboBox _cboRole = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtPassword = new() { UseSystemPasswordChar = true };
    private readonly Label _lblPasswordHint = new() { Text = "Tối thiểu 6 ký tự", ForeColor = Color.DimGray };
    private readonly CheckBox _chkActive = new() { Text = "Đang hoạt động", Checked = true };
    private readonly Button _btnNew = new() { Text = "Thêm mới" };
    private readonly Button _btnSave = new() { Text = "Lưu" };
    private readonly Button _btnReload = new() { Text = "Tải lại" };

    /// <summary>null = đang thêm mới; có giá trị = đang sửa nhân viên có mã này.</summary>
    private int? _editingId;
    /// <summary>true khi đang nạp lại bảng: bỏ qua SelectionChanged để không tự nhảy sang chế độ sửa.</summary>
    private bool _loading;

    public FrmStaff()
    {
        Text = "Q5 - Quản lý nhân viên";
        ClientSize = new Size(900, 460);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(820, 420);

        _grid.SetBounds(12, 12, 560, 436);
        _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _grid.Columns.Add("colId", "Mã");
        _grid.Columns.Add("colUsername", "Tên đăng nhập");
        _grid.Columns.Add("colFullName", "Họ tên");
        _grid.Columns.Add("colRole", "Vai trò");
        _grid.Columns.Add("colActive", "Trạng thái");
        _grid.Columns["colId"]!.FillWeight = 40;

        var panel = new Panel { Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right };
        panel.SetBounds(584, 12, 304, 436);

        int y = 0;
        _lblMode.SetBounds(0, y, 300, 24); y += 36;
        AddField(panel, "Tên đăng nhập", _txtUsername, ref y);
        AddField(panel, "Họ tên", _txtFullName, ref y);
        AddField(panel, "Vai trò", _cboRole, ref y);
        AddField(panel, "Mật khẩu", _txtPassword, ref y);
        _lblPasswordHint.SetBounds(0, y - 8, 300, 18); y += 16;
        _chkActive.SetBounds(0, y, 300, 24); y += 40;
        _btnNew.SetBounds(0, y, 95, 34);
        _btnSave.SetBounds(103, y, 95, 34);
        _btnReload.SetBounds(206, y, 95, 34);

        panel.Controls.AddRange(new Control[] { _lblMode, _lblPasswordHint, _chkActive, _btnNew, _btnSave, _btnReload });
        Controls.AddRange(new Control[] { _grid, panel });

        _cboRole.Items.AddRange(RoleChoices);
        _cboRole.SelectedIndex = 0;

        _grid.SelectionChanged += (_, _) => FillFromSelectedRow();
        _btnNew.Click += (_, _) => StartNew();
        _btnSave.Click += async (_, _) => await SaveAsync();
        _btnReload.Click += async (_, _) => await LoadUsersAsync();
        Shown += async (_, _) => await LoadUsersAsync();

        StartNew();
    }

    private static void AddField(Control parent, string label, Control input, ref int y)
    {
        var lbl = new Label { Text = label };
        lbl.SetBounds(0, y, 300, 18);
        input.SetBounds(0, y + 20, 300, 26);
        parent.Controls.Add(lbl);
        parent.Controls.Add(input);
        y += 56;
    }

    private async Task LoadUsersAsync()
    {
        _btnReload.Enabled = false;
        try
        {
            Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetUsers);
            if (IsError(resp, out string err)) { ShowError(err); return; }

            var users = resp.GetData<UserListDto>()?.Items ?? new List<UserDto>();
            int? keepId = _editingId;

            _loading = true;
            _grid.Rows.Clear();
            foreach (var u in users)
            {
                int i = _grid.Rows.Add(u.Id, u.Username, u.FullName, RoleText(u.Role), u.Active ? "Hoạt động" : "Đã khóa");
                _grid.Rows[i].Tag = u;
                if (!u.Active) _grid.Rows[i].DefaultCellStyle.ForeColor = Color.Gray;
            }
            _grid.ClearSelection();
            _loading = false;

            if (keepId is int id)
            {
                var row = _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => (r.Tag as UserDto)?.Id == id);
                if (row != null) row.Selected = true; else StartNew();
            }
        }
        catch (Exception ex)
        {
            ShowError("Không tải được danh sách nhân viên: " + ex.Message);
        }
        finally
        {
            _loading = false;
            _btnReload.Enabled = true;
        }
    }

    private void FillFromSelectedRow()
    {
        if (_loading || _grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not UserDto u) return;

        _editingId = u.Id;
        _lblMode.Text = $"Sửa nhân viên #{u.Id}";
        _txtUsername.Text = u.Username;
        _txtFullName.Text = u.FullName;
        _cboRole.SelectedItem = RoleChoices.FirstOrDefault(r => r.Value == u.Role) ?? RoleChoices[0];
        _txtPassword.Text = "";
        _lblPasswordHint.Text = "Để trống = giữ mật khẩu cũ";
        _chkActive.Checked = u.Active;
    }

    private void StartNew()
    {
        _editingId = null;
        _grid.ClearSelection();
        _lblMode.Text = "Thêm nhân viên mới";
        _txtUsername.Text = "";
        _txtFullName.Text = "";
        _cboRole.SelectedIndex = 0;
        _txtPassword.Text = "";
        _lblPasswordHint.Text = "Tối thiểu 6 ký tự";
        _chkActive.Checked = true;
        _txtUsername.Focus();
    }

    private async Task SaveAsync()
    {
        string username = _txtUsername.Text.Trim();
        string fullName = _txtFullName.Text.Trim();
        string password = _txtPassword.Text;
        string role = (_cboRole.SelectedItem as RoleChoice)?.Value ?? Roles.ThuNgan;

        if (username.Length == 0 || fullName.Length == 0)
        {
            ShowError("Nhập đủ tên đăng nhập và họ tên.");
            return;
        }
        if (_editingId is null && password.Length < 6)
        {
            ShowError("Nhân viên mới phải có mật khẩu tối thiểu 6 ký tự.");
            return;
        }

        _btnSave.Enabled = false;
        try
        {
            Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.SaveUser, new
            {
                id = _editingId,
                username,
                fullName,
                role,
                password = password.Length == 0 ? null : password,
                active = _chkActive.Checked,
            });
            if (IsError(resp, out string err)) { ShowError(err); return; }

            int savedId = resp.GetData<SaveOkDto>()?.Id ?? 0;
            bool wasNew = _editingId is null;
            _editingId = savedId;
            MessageBox.Show(this, wasNew ? $"Đã thêm nhân viên #{savedId}." : "Đã lưu thay đổi.",
                "Q5 - Nhân viên", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            ShowError("Không lưu được: " + ex.Message);
        }
        finally
        {
            _btnSave.Enabled = true;
        }
    }

    private static string RoleText(string role) =>
        RoleChoices.FirstOrDefault(r => r.Value == role)?.Text ?? role;

    private static bool IsError(Message resp, out string message)
    {
        message = "";
        if (resp.Type != MessageTypes.Error) return false;
        var e = resp.GetData<ErrorDto>();
        message = e?.Message ?? "Server từ chối yêu cầu.";
        return true;
    }

    private void ShowError(string text) =>
        MessageBox.Show(this, text, "Q5 - Nhân viên", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
