namespace ClientPOS
{
    partial class LoginForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            label1 = new Label();
            label2 = new Label();
            label3 = new Label();
            label4 = new Label();
            panel1 = new Panel();
            btnHienMatKhau = new Button();
            btnDangNhap = new Button();
            label5 = new Label();
            chbGhiNhoMatKhau = new CheckBox();
            txtMatKhau = new TextBox();
            txtTenDangNhap = new TextBox();
            panel1.SuspendLayout();
            SuspendLayout();
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(179, 48);
            label1.Name = "label1";
            label1.Size = new Size(180, 25);
            label1.TabIndex = 0;
            label1.Text = "QUẢN LÝ BÁN HÀNG";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(216, 95);
            label2.Name = "label2";
            label2.Size = new Size(100, 25);
            label2.TabIndex = 1;
            label2.Text = "Đăng nhập";
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(51, 178);
            label3.Name = "label3";
            label3.Size = new Size(129, 25);
            label3.TabIndex = 2;
            label3.Text = "Tên đăng nhập";
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(51, 294);
            label4.Name = "label4";
            label4.Size = new Size(86, 25);
            label4.TabIndex = 3;
            label4.Text = "Mật khẩu";
            // 
            // panel1
            // 
            panel1.BackColor = SystemColors.ButtonHighlight;
            panel1.Controls.Add(btnHienMatKhau);
            panel1.Controls.Add(btnDangNhap);
            panel1.Controls.Add(label5);
            panel1.Controls.Add(chbGhiNhoMatKhau);
            panel1.Controls.Add(txtMatKhau);
            panel1.Controls.Add(txtTenDangNhap);
            panel1.Controls.Add(label1);
            panel1.Controls.Add(label4);
            panel1.Controls.Add(label2);
            panel1.Controls.Add(label3);
            panel1.Location = new Point(341, 108);
            panel1.Name = "panel1";
            panel1.Size = new Size(551, 598);
            panel1.TabIndex = 4;
            // 
            // btnHienMatKhau
            // 
            btnHienMatKhau.Location = new Point(486, 328);
            btnHienMatKhau.Name = "btnHienMatKhau";
            btnHienMatKhau.Size = new Size(44, 34);
            btnHienMatKhau.TabIndex = 9;
            btnHienMatKhau.Text = "👁";
            btnHienMatKhau.UseVisualStyleBackColor = true;
            // 
            // btnDangNhap
            // 
            btnDangNhap.Location = new Point(216, 478);
            btnDangNhap.Name = "btnDangNhap";
            btnDangNhap.Size = new Size(112, 34);
            btnDangNhap.TabIndex = 8;
            btnDangNhap.Text = "Đăng nhập";
            btnDangNhap.UseVisualStyleBackColor = true;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(179, 541);
            label5.Name = "label5";
            label5.Size = new Size(200, 25);
            label5.TabIndex = 7;
            label5.Text = "Trạng thái kết nối server";
            // 
            // chbGhiNhoMatKhau
            // 
            chbGhiNhoMatKhau.AutoSize = true;
            chbGhiNhoMatKhau.Location = new Point(51, 402);
            chbGhiNhoMatKhau.Name = "chbGhiNhoMatKhau";
            chbGhiNhoMatKhau.Size = new Size(179, 29);
            chbGhiNhoMatKhau.TabIndex = 6;
            chbGhiNhoMatKhau.Text = "Ghi nhớ mật khẩu";
            chbGhiNhoMatKhau.UseVisualStyleBackColor = true;
            // 
            // txtMatKhau
            // 
            txtMatKhau.BorderStyle = BorderStyle.FixedSingle;
            txtMatKhau.Location = new Point(51, 331);
            txtMatKhau.Name = "txtMatKhau";
            txtMatKhau.Size = new Size(429, 31);
            txtMatKhau.TabIndex = 5;
            txtMatKhau.UseSystemPasswordChar = true;
            // 
            // txtTenDangNhap
            // 
            txtTenDangNhap.BorderStyle = BorderStyle.FixedSingle;
            txtTenDangNhap.Location = new Point(51, 215);
            txtTenDangNhap.Name = "txtTenDangNhap";
            txtTenDangNhap.Size = new Size(429, 31);
            txtTenDangNhap.TabIndex = 4;
            // 
            // LoginForm
            // 
            AutoScaleDimensions = new SizeF(10F, 25F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1209, 928);
            Controls.Add(panel1);
            Name = "LoginForm";
            Text = "LoginForm";
            panel1.ResumeLayout(false);
            panel1.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Label label1;
        private Label label2;
        private Label label3;
        private Label label4;
        private Panel panel1;
        private TextBox txtMatKhau;
        private TextBox txtTenDangNhap;
        private Button btnDangNhap;
        private Label label5;
        private CheckBox chbGhiNhoMatKhau;
        private Button btnHienMatKhau;
    }
}