using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QLBH.Ui;

/// <summary>
/// Giao diện dùng chung cho ClientPOS và ClientManager.
/// Gọi UiTheme.Install() một lần trong Program.Main: mọi cửa sổ mở ra sau đó (kể cả form có file Designer)
/// được tô màu tự động. Chỉ đổi màu sắc, font chữ, kiểu viền; KHÔNG đổi vị trí hay kích thước control,
/// nên không làm lệch bố cục form của các thành viên.
/// Control nào đã được đặt màu riêng (khác màu mặc định của Windows) thì giữ nguyên.
/// </summary>
public static class UiTheme
{
    // Bảng màu
    public static readonly Color Primary = Color.FromArgb(16, 150, 104);       // xanh lá chủ đạo
    public static readonly Color PrimaryDark = Color.FromArgb(11, 112, 78);
    public static readonly Color PrimaryLight = Color.FromArgb(209, 250, 229);
    public static readonly Color Success = Color.FromArgb(22, 163, 74);         // xanh lá
    public static readonly Color SuccessDark = Color.FromArgb(21, 128, 61);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);          // đỏ
    public static readonly Color Warning = Color.FromArgb(217, 119, 6);         // cam
    public static readonly Color Surface = Color.FromArgb(243, 246, 250);       // nền cửa sổ
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color MutedText = Color.FromArgb(100, 116, 139);
    public static readonly Color HeaderDark = Color.FromArgb(37, 42, 55);

    public const string FontFamily = "Segoe UI";

    private static readonly HashSet<Form> Themed = new();
    private static bool _installed;

    // Nhóm từ khóa để tô màu nút theo ý nghĩa.
    private static readonly string[] PrimaryWords =
        { "thanh toán", "lưu", "đăng nhập", "thu nợ", "xem", "nhập kho", "nhập hàng", "thêm", "tìm", "ok", "xác nhận" };
    private static readonly string[] DangerWords = { "xóa", "xoá", "hủy", "huỷ", "đăng xuất", "ngừng" };

    public static void Install()
    {
        if (_installed) return;
        _installed = true;
        Application.Idle += (_, _) => ApplyToOpenForms();
    }

    private static void ApplyToOpenForms()
    {
        foreach (Form f in Application.OpenForms.Cast<Form>().ToList())
        {
            if (f.IsDisposed || Themed.Contains(f) || f is Toast) continue;
            Themed.Add(f);
            f.FormClosed += (_, _) => Themed.Remove(f);
            Apply(f);
        }
    }

    /// <summary>Tô màu một control và toàn bộ control con (kể cả control thêm vào sau này).</summary>
    public static void Apply(Control root)
    {
        StyleOne(root);
        foreach (Control c in root.Controls) Apply(c);
        root.ControlAdded -= OnControlAdded;
        root.ControlAdded += OnControlAdded;
    }

    private static void OnControlAdded(object? sender, ControlEventArgs e)
    {
        if (e.Control != null) Apply(e.Control);
    }

    private static bool IsDefault(Color c) =>
        c == SystemColors.Control || c == SystemColors.ControlLight || c == Color.Empty || c == SystemColors.ButtonFace;

    private static void StyleOne(Control c)
    {
        if (c.Tag is "no-theme") return;

        switch (c)
        {
            case Form f:
                if (IsDefault(f.BackColor)) f.BackColor = Surface;
                f.ForeColor = Text;
                break;

            case Button b:
                StyleButton(b);
                break;

            case DataGridView g:
                StyleGrid(g);
                break;

            case TextBox t:
                t.BorderStyle = BorderStyle.FixedSingle;
                if (!t.ReadOnly && IsDefault(t.BackColor)) t.BackColor = Card;
                break;

            case ComboBox cb:
                cb.FlatStyle = FlatStyle.Flat;
                break;

            case NumericUpDown n:
                n.BorderStyle = BorderStyle.FixedSingle;
                break;

            case Label l:
                StyleLabel(l);
                break;

            case GroupBox gb:
                gb.ForeColor = PrimaryDark;
                break;
        }
    }

    private static void StyleLabel(Label l)
    {
        string text = l.Text.Trim();
        // Tiêu đề viết hoa (TÌM SẢN PHẨM, GIỎ HÀNG...) thì in đậm, màu xanh đậm.
        bool isHeading = text.Length >= 4 && text.Any(char.IsLetter) && text == text.ToUpperInvariant();
        if (isHeading && l.ForeColor == SystemColors.ControlText)
        {
            l.ForeColor = PrimaryDark;
            l.Font = new Font(l.Font, FontStyle.Bold);
        }
    }

    private static void StyleButton(Button b)
    {
        b.Cursor = Cursors.Hand;
        // Nút đã được thành viên tự tô màu thì giữ nguyên, chỉ bỏ viền thô.
        if (!b.UseVisualStyleBackColor && !IsDefault(b.BackColor))
        {
            if (b.FlatStyle == FlatStyle.Flat) b.FlatAppearance.BorderSize = 0;
            return;
        }

        string t = b.Text.ToLowerInvariant();
        b.FlatStyle = FlatStyle.Flat;
        b.UseVisualStyleBackColor = false;
        b.Font = new Font(FontFamily, b.Font.Size, FontStyle.Bold);

        if (t.Contains("thanh toán"))
            Fill(b, Success, SuccessDark);
        else if (DangerWords.Any(t.Contains))
            Outline(b, Danger);
        else if (PrimaryWords.Any(t.Contains))
            Fill(b, Primary, PrimaryDark);
        else
            Outline(b, PrimaryDark);
    }

    private static void Fill(Button b, Color back, Color hover)
    {
        b.BackColor = back;
        b.ForeColor = Color.White;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = hover;
        b.FlatAppearance.MouseDownBackColor = hover;
    }

    private static void Outline(Button b, Color color)
    {
        b.BackColor = Card;
        b.ForeColor = color;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = color;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
        b.FlatAppearance.MouseDownBackColor = Border;
    }

    private static void StyleGrid(DataGridView g)
    {
        g.BackgroundColor = Card;
        g.BorderStyle = BorderStyle.None;
        g.GridColor = Border;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.EnableHeadersVisualStyles = false;

        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersDefaultCellStyle.BackColor = HeaderDark;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = HeaderDark;
        g.ColumnHeadersDefaultCellStyle.Font = new Font(FontFamily, g.Font.Size, FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 0, 0);
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = Math.Max(g.ColumnHeadersHeight, 36);

        g.RowHeadersDefaultCellStyle.BackColor = Card;
        g.RowHeadersDefaultCellStyle.SelectionBackColor = PrimaryLight;

        g.DefaultCellStyle.BackColor = Card;
        g.DefaultCellStyle.ForeColor = Text;
        g.DefaultCellStyle.SelectionBackColor = PrimaryLight;
        g.DefaultCellStyle.SelectionForeColor = Text;
        g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        g.AlternatingRowsDefaultCellStyle.SelectionBackColor = PrimaryLight;
        g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Text;

        g.RowTemplate.Height = Math.Max(g.RowTemplate.Height, 30);
        foreach (DataGridViewRow r in g.Rows)
            if (r.Height < 30) r.Height = 30;
    }

    /// <summary>Hiện thông báo nhỏ ở góc dưới bên phải màn hình, tự tắt sau vài giây.</summary>
    public static void ShowToast(string title, string body, Color? accent = null) =>
        Toast.Display(title, body, accent ?? Success);
}

/// <summary>Thông báo nổi ở góc màn hình, không chiếm focus, không cần bấm OK.</summary>
public sealed class Toast : Form
{
    private static readonly List<Toast> Open = new();
    private const int W = 360, H = 88, Gap = 10;

    private Toast(string title, string body, Color accent)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = UiTheme.Card;
        Size = new Size(W, H);
        Padding = new Padding(1);

        var bar = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = accent };
        var lblTitle = new Label
        {
            Text = title, AutoSize = false, Location = new Point(20, 12), Size = new Size(W - 36, 24),
            Font = new Font(UiTheme.FontFamily, 11F, FontStyle.Bold), ForeColor = UiTheme.Text,
        };
        var lblBody = new Label
        {
            Text = body, AutoSize = false, Location = new Point(20, 38), Size = new Size(W - 36, 42),
            Font = new Font(UiTheme.FontFamily, 9.5F), ForeColor = UiTheme.MutedText,
        };
        Controls.AddRange(new Control[] { lblTitle, lblBody, bar });
        foreach (Control c in Controls) c.Click += (_, _) => Close();
        Click += (_, _) => Close();
        Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);

        var timer = new System.Windows.Forms.Timer { Interval = 5000 };
        timer.Tick += (_, _) => { timer.Stop(); Close(); };
        Shown += (_, _) => timer.Start();
        FormClosed += (_, _) => { timer.Dispose(); Open.Remove(this); Relayout(); };
    }

    protected override bool ShowWithoutActivation => true;

    public static void Display(string title, string body, Color accent)
    {
        var t = new Toast(title, body, accent);
        Open.Add(t);
        Relayout();
        t.Show();
    }

    private static void Relayout()
    {
        Rectangle area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        int y = area.Bottom - Gap;
        for (int i = Open.Count - 1; i >= 0; i--)
        {
            y -= H;
            Open[i].Location = new Point(area.Right - W - Gap, y);
            y -= Gap;
        }
    }
}
