namespace ClientPOS
{
    partial class POSForm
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
            panel1 = new Panel();
            btnDangXuat = new Button();
            label2 = new Label();
            label1 = new Label();
            panel2 = new Panel();
            btnThemVaoGio = new Button();
            txtTimSanPham = new TextBox();
            dataGridView1 = new DataGridView();
            colMaSP = new DataGridViewTextBoxColumn();
            colSanPham = new DataGridViewTextBoxColumn();
            colGia = new DataGridViewTextBoxColumn();
            colCon = new DataGridViewTextBoxColumn();
            label3 = new Label();
            panel3 = new Panel();
            btnXoaSanPham = new Button();
            dataGridView2 = new DataGridView();
            colGioSanPham = new DataGridViewTextBoxColumn();
            colGioSoLuong = new DataGridViewTextBoxColumn();
            colGioGia = new DataGridViewTextBoxColumn();
            colGioTien = new DataGridViewTextBoxColumn();
            label4 = new Label();
            panel4 = new Panel();
            label13 = new Label();
            label12 = new Label();
            label14 = new Label();
            cboPaymentMethod = new ComboBox();
            label15 = new Label();
            txtCustomerId = new TextBox();
            txtKhachDua = new TextBox();
            txtGhiChu = new TextBox();
            btnThanhToan = new Button();
            btnXoaGio = new Button();
            label11 = new Label();
            label10 = new Label();
            label9 = new Label();
            label8 = new Label();
            label7 = new Label();
            label6 = new Label();
            label5 = new Label();
            panel1.SuspendLayout();
            panel2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            panel3.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView2).BeginInit();
            panel4.SuspendLayout();
            SuspendLayout();
            // 
            // panel1
            // 
            panel1.Controls.Add(btnDangXuat);
            panel1.Controls.Add(label2);
            panel1.Controls.Add(label1);
            panel1.Location = new Point(40, 41);
            panel1.Name = "panel1";
            panel1.Size = new Size(1363, 65);
            panel1.TabIndex = 2;
            // 
            // btnDangXuat
            // 
            btnDangXuat.Location = new Point(1200, 11);
            btnDangXuat.Name = "btnDangXuat";
            btnDangXuat.Size = new Size(122, 40);
            btnDangXuat.TabIndex = 2;
            btnDangXuat.Text = "Đăng xuất";
            btnDangXuat.UseVisualStyleBackColor = true;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(645, 19);
            label2.Name = "label2";
            label2.Size = new Size(59, 25);
            label2.TabIndex = 1;
            label2.Text = "label2";
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(544, 19);
            label1.Name = "label1";
            label1.Size = new Size(95, 25);
            label1.TabIndex = 0;
            label1.Text = "Nhân viên:";
            // 
            // panel2
            // 
            panel2.Controls.Add(btnThemVaoGio);
            panel2.Controls.Add(txtTimSanPham);
            panel2.Controls.Add(dataGridView1);
            panel2.Controls.Add(label3);
            panel2.Location = new Point(40, 112);
            panel2.Name = "panel2";
            panel2.Size = new Size(636, 483);
            panel2.TabIndex = 3;
            // 
            // btnThemVaoGio
            // 
            btnThemVaoGio.Location = new Point(15, 440);
            btnThemVaoGio.Name = "btnThemVaoGio";
            btnThemVaoGio.Size = new Size(215, 34);
            btnThemVaoGio.TabIndex = 3;
            btnThemVaoGio.Text = "Thêm vào giỏ";
            btnThemVaoGio.UseVisualStyleBackColor = true;
            // 
            // txtTimSanPham
            // 
            txtTimSanPham.Location = new Point(15, 49);
            txtTimSanPham.Name = "txtTimSanPham";
            txtTimSanPham.Size = new Size(618, 31);
            txtTimSanPham.TabIndex = 2;
            // 
            // dataGridView1
            // 
            dataGridView1.AllowUserToAddRows = false;
            dataGridView1.AllowUserToDeleteRows = false;
            dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dataGridView1.BackgroundColor = SystemColors.Control;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.Columns.AddRange(new DataGridViewColumn[] { colMaSP, colSanPham, colGia, colCon });
            dataGridView1.Location = new Point(3, 105);
            dataGridView1.Name = "dataGridView1";
            dataGridView1.ReadOnly = true;
            dataGridView1.RowHeadersWidth = 62;
            dataGridView1.Size = new Size(630, 329);
            dataGridView1.TabIndex = 1;
            // 
            // colMaSP
            // 
            colMaSP.HeaderText = "Mã";
            colMaSP.MinimumWidth = 8;
            colMaSP.Name = "colMaSP";
            colMaSP.ReadOnly = true;
            // 
            // colSanPham
            // 
            colSanPham.HeaderText = "Sản phẩm";
            colSanPham.MinimumWidth = 8;
            colSanPham.Name = "colSanPham";
            colSanPham.ReadOnly = true;
            // 
            // colGia
            // 
            colGia.HeaderText = "Giá";
            colGia.MinimumWidth = 8;
            colGia.Name = "colGia";
            colGia.ReadOnly = true;
            // 
            // colCon
            // 
            colCon.HeaderText = "Còn";
            colCon.MinimumWidth = 8;
            colCon.Name = "colCon";
            colCon.ReadOnly = true;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(15, 21);
            label3.Name = "label3";
            label3.Size = new Size(138, 25);
            label3.TabIndex = 0;
            label3.Text = "TÌM SẢN PHẨM";
            // 
            // panel3
            // 
            panel3.Controls.Add(btnXoaSanPham);
            panel3.Controls.Add(dataGridView2);
            panel3.Controls.Add(label4);
            panel3.Location = new Point(682, 112);
            panel3.Name = "panel3";
            panel3.Size = new Size(721, 483);
            panel3.TabIndex = 4;
            // 
            // btnXoaSanPham
            // 
            btnXoaSanPham.Location = new Point(36, 440);
            btnXoaSanPham.Name = "btnXoaSanPham";
            btnXoaSanPham.Size = new Size(155, 34);
            btnXoaSanPham.TabIndex = 3;
            btnXoaSanPham.Text = "Xóa sản phẩm";
            btnXoaSanPham.UseVisualStyleBackColor = true;
            // 
            // dataGridView2
            // 
            dataGridView2.AllowUserToAddRows = false;
            dataGridView2.AllowUserToDeleteRows = false;
            dataGridView2.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dataGridView2.BackgroundColor = SystemColors.Control;
            dataGridView2.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView2.Columns.AddRange(new DataGridViewColumn[] { colGioSanPham, colGioSoLuong, colGioGia, colGioTien });
            dataGridView2.Location = new Point(3, 49);
            dataGridView2.Name = "dataGridView2";
            dataGridView2.ReadOnly = true;
            dataGridView2.RowHeadersWidth = 62;
            dataGridView2.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dataGridView2.Size = new Size(715, 385);
            dataGridView2.TabIndex = 1;
            // 
            // colGioSanPham
            // 
            colGioSanPham.HeaderText = "Sản phẩm";
            colGioSanPham.MinimumWidth = 8;
            colGioSanPham.Name = "colGioSanPham";
            colGioSanPham.ReadOnly = true;
            // 
            // colGioSoLuong
            // 
            colGioSoLuong.HeaderText = "Số lượng";
            colGioSoLuong.MinimumWidth = 8;
            colGioSoLuong.Name = "colGioSoLuong";
            colGioSoLuong.ReadOnly = true;
            // 
            // colGioGia
            // 
            colGioGia.HeaderText = "Giá";
            colGioGia.MinimumWidth = 8;
            colGioGia.Name = "colGioGia";
            colGioGia.ReadOnly = true;
            // 
            // colGioTien
            // 
            colGioTien.HeaderText = "Tiền";
            colGioTien.MinimumWidth = 8;
            colGioTien.Name = "colGioTien";
            colGioTien.ReadOnly = true;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(17, 21);
            label4.Name = "label4";
            label4.Size = new Size(98, 25);
            label4.TabIndex = 0;
            label4.Text = "GIỎ HÀNG";
            // 
            // panel4
            // 
            panel4.Controls.Add(cboPaymentMethod);
            panel4.Controls.Add(label14);
            panel4.Controls.Add(txtCustomerId);
            panel4.Controls.Add(label15);
            panel4.Controls.Add(label13);
            panel4.Controls.Add(label12);
            panel4.Controls.Add(txtKhachDua);
            panel4.Controls.Add(txtGhiChu);
            panel4.Controls.Add(btnThanhToan);
            panel4.Controls.Add(btnXoaGio);
            panel4.Controls.Add(label11);
            panel4.Controls.Add(label10);
            panel4.Controls.Add(label9);
            panel4.Controls.Add(label8);
            panel4.Controls.Add(label7);
            panel4.Controls.Add(label6);
            panel4.Controls.Add(label5);
            panel4.Location = new Point(40, 601);
            panel4.Name = "panel4";
            panel4.Size = new Size(1363, 233);
            panel4.TabIndex = 5;
            // 
            // label13
            // 
            label13.AutoSize = true;
            label13.Location = new Point(1020, 116);
            label13.Name = "label13";
            label13.Size = new Size(49, 25);
            label13.TabIndex = 12;
            label13.Text = "VNĐ";
            // 
            // label14
            //
            label14.AutoSize = true;
            label14.Location = new Point(1050, 29);
            label14.Name = "label14";
            label14.Size = new Size(94, 25);
            label14.TabIndex = 13;
            label14.Text = "Thanh toán:";
            //
            // cboPaymentMethod
            //
            cboPaymentMethod.DropDownStyle = ComboBoxStyle.DropDownList;
            cboPaymentMethod.FormattingEnabled = true;
            cboPaymentMethod.Location = new Point(1155, 25);
            cboPaymentMethod.Name = "cboPaymentMethod";
            cboPaymentMethod.Size = new Size(185, 33);
            cboPaymentMethod.TabIndex = 14;
            //
            // label15
            //
            label15.AutoSize = true;
            label15.Location = new Point(1050, 77);
            label15.Name = "label15";
            label15.Size = new Size(79, 25);
            label15.TabIndex = 15;
            label15.Text = "Mã khách:";
            //
            // txtCustomerId
            //
            txtCustomerId.Location = new Point(1155, 73);
            txtCustomerId.Name = "txtCustomerId";
            txtCustomerId.Size = new Size(185, 31);
            txtCustomerId.TabIndex = 16;
            txtCustomerId.Visible = false;
            label15.Visible = false;
            //
            // label12
            // 
            label12.AutoSize = true;
            label12.Location = new Point(840, 158);
            label12.Name = "label12";
            label12.Size = new Size(69, 25);
            label12.TabIndex = 11;
            label12.Text = "label12";
            // 
            // txtKhachDua
            // 
            txtKhachDua.Location = new Point(840, 110);
            txtKhachDua.Name = "txtKhachDua";
            txtKhachDua.Size = new Size(174, 31);
            txtKhachDua.TabIndex = 10;
            // 
            // txtGhiChu
            // 
            txtGhiChu.Location = new Point(104, 24);
            txtGhiChu.Multiline = true;
            txtGhiChu.Name = "txtGhiChu";
            txtGhiChu.Size = new Size(459, 175);
            txtGhiChu.TabIndex = 9;
            // 
            // btnThanhToan
            // 
            btnThanhToan.Location = new Point(1109, 194);
            btnThanhToan.Name = "btnThanhToan";
            btnThanhToan.Size = new Size(154, 34);
            btnThanhToan.TabIndex = 8;
            btnThanhToan.Text = "THANH TOÁN";
            btnThanhToan.UseVisualStyleBackColor = true;
            // 
            // btnXoaGio
            // 
            btnXoaGio.Location = new Point(991, 194);
            btnXoaGio.Name = "btnXoaGio";
            btnXoaGio.Size = new Size(112, 34);
            btnXoaGio.TabIndex = 7;
            btnXoaGio.Text = "XÓA GIỎ";
            btnXoaGio.UseVisualStyleBackColor = true;
            // 
            // label11
            // 
            label11.AutoSize = true;
            label11.Location = new Point(840, 77);
            label11.Name = "label11";
            label11.Size = new Size(69, 25);
            label11.TabIndex = 6;
            label11.Text = "label11";
            // 
            // label10
            // 
            label10.AutoSize = true;
            label10.Location = new Point(731, 158);
            label10.Name = "label10";
            label10.Size = new Size(89, 25);
            label10.TabIndex = 5;
            label10.Text = "Tiền thừa:";
            // 
            // label9
            // 
            label9.AutoSize = true;
            label9.Location = new Point(731, 116);
            label9.Name = "label9";
            label9.Size = new Size(99, 25);
            label9.TabIndex = 4;
            label9.Text = "Khách đưa:";
            // 
            // label8
            // 
            label8.AutoSize = true;
            label8.Location = new Point(731, 77);
            label8.Name = "label8";
            label8.Size = new Size(102, 25);
            label8.TabIndex = 3;
            label8.Text = "Tổng cộng:";
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Location = new Point(821, 19);
            label7.Name = "label7";
            label7.Size = new Size(59, 25);
            label7.TabIndex = 2;
            label7.Text = "label7";
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Location = new Point(645, 19);
            label6.Name = "label6";
            label6.Size = new Size(170, 25);
            label6.TabIndex = 1;
            label6.Text = "Số lượng mặt hàng:";
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(15, 30);
            label5.Name = "label5";
            label5.Size = new Size(83, 25);
            label5.TabIndex = 0;
            label5.Text = "GHI CHÚ";
            // 
            // POSForm
            // 
            AutoScaleDimensions = new SizeF(10F, 25F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1415, 846);
            Controls.Add(panel4);
            Controls.Add(panel3);
            Controls.Add(panel2);
            Controls.Add(panel1);
            Name = "POSForm";
            Text = "POSForm";
            panel1.ResumeLayout(false);
            panel1.PerformLayout();
            panel2.ResumeLayout(false);
            panel2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
            panel3.ResumeLayout(false);
            panel3.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView2).EndInit();
            panel4.ResumeLayout(false);
            panel4.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel panel1;
        private Label label2;
        private Label label1;
        private Panel panel2;
        private Panel panel3;
        private Panel panel4;
        private Button btnDangXuat;
        private TextBox txtTimSanPham;
        private DataGridView dataGridView1;
        private Label label3;
        private Button btnXoaSanPham;
        private DataGridView dataGridView2;
        private Label label4;
        private TextBox txtKhachDua;
        private TextBox txtGhiChu;
        private Button btnThanhToan;
        private Button btnXoaGio;
        private Label label11;
        private Label label10;
        private Label label9;
        private Label label8;
        private Label label7;
        private Label label6;
        private Label label5;
        private Button btnThemVaoGio;
        private Label label12;
        private Label label13;
        private Label label14;
        private ComboBox cboPaymentMethod;
        private Label label15;
        private TextBox txtCustomerId;
        private DataGridViewTextBoxColumn colMaSP;
        private DataGridViewTextBoxColumn colSanPham;
        private DataGridViewTextBoxColumn colGia;
        private DataGridViewTextBoxColumn colCon;
        private DataGridViewTextBoxColumn colGioSanPham;
        private DataGridViewTextBoxColumn colGioSoLuong;
        private DataGridViewTextBoxColumn colGioGia;
        private DataGridViewTextBoxColumn colGioTien;
    }
}