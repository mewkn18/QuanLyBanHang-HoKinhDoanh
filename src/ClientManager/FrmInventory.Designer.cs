namespace ClientManager
{
    partial class FrmInventory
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
            this.components = new System.ComponentModel.Container();
            this.pnlTop = new System.Windows.Forms.Panel();
            this.lblHeader = new System.Windows.Forms.Label();
            this.chkLowStockOnly = new System.Windows.Forms.CheckBox();
            this.lblThreshold = new System.Windows.Forms.Label();
            this.numThreshold = new System.Windows.Forms.NumericUpDown();
            this.btnRefresh = new System.Windows.Forms.Button();
            this.grpImport = new System.Windows.Forms.GroupBox();
            this.lblSelectedId = new System.Windows.Forms.Label();
            this.txtProductId = new System.Windows.Forms.TextBox();
            this.lblSelectedName = new System.Windows.Forms.Label();
            this.txtProductName = new System.Windows.Forms.TextBox();
            this.lblCurrentStock = new System.Windows.Forms.Label();
            this.txtCurrentStock = new System.Windows.Forms.TextBox();
            this.lblImportQty = new System.Windows.Forms.Label();
            this.numImportQty = new System.Windows.Forms.NumericUpDown();
            this.lblNote = new System.Windows.Forms.Label();
            this.txtNote = new System.Windows.Forms.TextBox();
            this.btnImport = new System.Windows.Forms.Button();
            this.lblSummary = new System.Windows.Forms.Label();
            this.dgvInventory = new System.Windows.Forms.DataGridView();
            this.colId = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colName = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colCategory = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colStock = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colUnit = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colStatus = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.pnlTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numThreshold)).BeginInit();
            this.grpImport.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numImportQty)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.dgvInventory)).BeginInit();
            this.SuspendLayout();
            // 
            // pnlTop
            // 
            this.pnlTop.BackColor = System.Drawing.Color.White;
            this.pnlTop.Controls.Add(this.btnRefresh);
            this.pnlTop.Controls.Add(this.numThreshold);
            this.pnlTop.Controls.Add(this.lblThreshold);
            this.pnlTop.Controls.Add(this.chkLowStockOnly);
            this.pnlTop.Controls.Add(this.lblHeader);
            this.pnlTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlTop.Location = new System.Drawing.Point(0, 0);
            this.pnlTop.Name = "pnlTop";
            this.pnlTop.Size = new System.Drawing.Size(960, 64);
            this.pnlTop.TabIndex = 0;
            // 
            // lblHeader
            // 
            this.lblHeader.AutoSize = true;
            this.lblHeader.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
            this.lblHeader.ForeColor = System.Drawing.Color.FromArgb(30, 64, 175);
            this.lblHeader.Location = new System.Drawing.Point(16, 18);
            this.lblHeader.Name = "lblHeader";
            this.lblHeader.Size = new System.Drawing.Size(288, 25);
            this.lblHeader.TabIndex = 0;
            this.lblHeader.Text = "Q3 - QUẢN LÝ KHO & NHẬP HÀNG";
            // 
            // chkLowStockOnly
            // 
            this.chkLowStockOnly.AutoSize = true;
            this.chkLowStockOnly.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            this.chkLowStockOnly.ForeColor = System.Drawing.Color.Crimson;
            this.chkLowStockOnly.Location = new System.Drawing.Point(390, 21);
            this.chkLowStockOnly.Name = "chkLowStockOnly";
            this.chkLowStockOnly.Size = new System.Drawing.Size(218, 21);
            this.chkLowStockOnly.TabIndex = 1;
            this.chkLowStockOnly.Text = "Chỉ hiện sắp hết hàng (F3) <=";
            this.chkLowStockOnly.UseVisualStyleBackColor = true;
            this.chkLowStockOnly.CheckedChanged += new System.EventHandler(this.chkLowStockOnly_CheckedChanged);
            // 
            // lblThreshold
            // 
            this.lblThreshold.AutoSize = true;
            this.lblThreshold.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.lblThreshold.ForeColor = System.Drawing.Color.DimGray;
            this.lblThreshold.Location = new System.Drawing.Point(682, 23);
            this.lblThreshold.Name = "lblThreshold";
            this.lblThreshold.Size = new System.Drawing.Size(96, 15);
            this.lblThreshold.TabIndex = 2;
            this.lblThreshold.Text = "(Ngưỡng cảnh báo)";
            // 
            // numThreshold
            // 
            this.numThreshold.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
            this.numThreshold.Location = new System.Drawing.Point(612, 18);
            this.numThreshold.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
            this.numThreshold.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numThreshold.Name = "numThreshold";
            this.numThreshold.Size = new System.Drawing.Size(64, 25);
            this.numThreshold.TabIndex = 3;
            this.numThreshold.Value = new decimal(new int[] { 10, 0, 0, 0 });
            this.numThreshold.ValueChanged += new System.EventHandler(this.numThreshold_ValueChanged);
            // 
            // btnRefresh
            // 
            this.btnRefresh.BackColor = System.Drawing.Color.FromArgb(100, 116, 139);
            this.btnRefresh.FlatAppearance.BorderSize = 0;
            this.btnRefresh.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnRefresh.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            this.btnRefresh.ForeColor = System.Drawing.Color.White;
            this.btnRefresh.Location = new System.Drawing.Point(820, 17);
            this.btnRefresh.Name = "btnRefresh";
            this.btnRefresh.Size = new System.Drawing.Size(122, 28);
            this.btnRefresh.TabIndex = 4;
            this.btnRefresh.Text = "Làm mới kho";
            this.btnRefresh.UseVisualStyleBackColor = false;
            this.btnRefresh.Click += new System.EventHandler(this.btnRefresh_Click);
            // 
            // grpImport
            // 
            this.grpImport.BackColor = System.Drawing.Color.White;
            this.grpImport.Controls.Add(this.lblSummary);
            this.grpImport.Controls.Add(this.btnImport);
            this.grpImport.Controls.Add(this.txtNote);
            this.grpImport.Controls.Add(this.lblNote);
            this.grpImport.Controls.Add(this.numImportQty);
            this.grpImport.Controls.Add(this.lblImportQty);
            this.grpImport.Controls.Add(this.txtCurrentStock);
            this.grpImport.Controls.Add(this.lblCurrentStock);
            this.grpImport.Controls.Add(this.txtProductName);
            this.grpImport.Controls.Add(this.lblSelectedName);
            this.grpImport.Controls.Add(this.txtProductId);
            this.grpImport.Controls.Add(this.lblSelectedId);
            this.grpImport.Dock = System.Windows.Forms.DockStyle.Right;
            this.grpImport.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            this.grpImport.Location = new System.Drawing.Point(650, 64);
            this.grpImport.Name = "grpImport";
            this.grpImport.Size = new System.Drawing.Size(310, 496);
            this.grpImport.TabIndex = 1;
            this.grpImport.TabStop = false;
            this.grpImport.Text = "Phiếu nhập hàng (IMPORT_STOCK)";
            // 
            // lblSelectedId
            // 
            this.lblSelectedId.AutoSize = true;
            this.lblSelectedId.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.lblSelectedId.Location = new System.Drawing.Point(18, 34);
            this.lblSelectedId.Name = "lblSelectedId";
            this.lblSelectedId.Size = new System.Drawing.Size(95, 17);
            this.lblSelectedId.TabIndex = 0;
            this.lblSelectedId.Text = "Mã sản phẩm:";
            // 
            // txtProductId
            // 
            this.txtProductId.Font = new System.Drawing.Font("Segoe UI", 10F);
            this.txtProductId.Location = new System.Drawing.Point(18, 55);
            this.txtProductId.Name = "txtProductId";
            this.txtProductId.ReadOnly = true;
            this.txtProductId.Size = new System.Drawing.Size(270, 25);
            this.txtProductId.TabIndex = 1;
            // 
            // lblSelectedName
            // 
            this.lblSelectedName.AutoSize = true;
            this.lblSelectedName.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.lblSelectedName.Location = new System.Drawing.Point(18, 92);
            this.lblSelectedName.Name = "lblSelectedName";
            this.lblSelectedName.Size = new System.Drawing.Size(99, 17);
            this.lblSelectedName.TabIndex = 2;
            this.lblSelectedName.Text = "Tên sản phẩm:";
            // 
            // txtProductName
            // 
            this.txtProductName.Font = new System.Drawing.Font("Segoe UI", 10F);
            this.txtProductName.Location = new System.Drawing.Point(18, 113);
            this.txtProductName.Name = "txtProductName";
            this.txtProductName.ReadOnly = true;
            this.txtProductName.Size = new System.Drawing.Size(270, 25);
            this.txtProductName.TabIndex = 3;
            // 
            // lblCurrentStock
            // 
            this.lblCurrentStock.AutoSize = true;
            this.lblCurrentStock.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.lblCurrentStock.Location = new System.Drawing.Point(18, 150);
            this.lblCurrentStock.Name = "lblCurrentStock";
            this.lblCurrentStock.Size = new System.Drawing.Size(107, 17);
            this.lblCurrentStock.TabIndex = 4;
            this.lblCurrentStock.Text = "Tồn kho hiện tại:";
            // 
            // txtCurrentStock
            // 
            this.txtCurrentStock.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
            this.txtCurrentStock.Location = new System.Drawing.Point(18, 171);
            this.txtCurrentStock.Name = "txtCurrentStock";
            this.txtCurrentStock.ReadOnly = true;
            this.txtCurrentStock.Size = new System.Drawing.Size(270, 25);
            this.txtCurrentStock.TabIndex = 5;
            // 
            // lblImportQty
            // 
            this.lblImportQty.AutoSize = true;
            this.lblImportQty.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.lblImportQty.Location = new System.Drawing.Point(18, 208);
            this.lblImportQty.Name = "lblImportQty";
            this.lblImportQty.Size = new System.Drawing.Size(134, 17);
            this.lblImportQty.TabIndex = 6;
            this.lblImportQty.Text = "Số lượng nhập thêm:";
            // 
            // numImportQty
            // 
            this.numImportQty.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold);
            this.numImportQty.Location = new System.Drawing.Point(18, 229);
            this.numImportQty.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            this.numImportQty.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numImportQty.Name = "numImportQty";
            this.numImportQty.Size = new System.Drawing.Size(270, 26);
            this.numImportQty.TabIndex = 7;
            this.numImportQty.Value = new decimal(new int[] { 10, 0, 0, 0 });
            // 
            // lblNote
            // 
            this.lblNote.AutoSize = true;
            this.lblNote.Font = new System.Drawing.Font("Segoe UI", 9.5F);
            this.lblNote.Location = new System.Drawing.Point(18, 268);
            this.lblNote.Name = "lblNote";
            this.lblNote.Size = new System.Drawing.Size(123, 17);
            this.lblNote.TabIndex = 8;
            this.lblNote.Text = "Ghi chú nhập hàng:";
            // 
            // txtNote
            // 
            this.txtNote.Font = new System.Drawing.Font("Segoe UI", 10F);
            this.txtNote.Location = new System.Drawing.Point(18, 289);
            this.txtNote.Name = "txtNote";
            this.txtNote.Size = new System.Drawing.Size(270, 25);
            this.txtNote.TabIndex = 9;
            // 
            // btnImport
            // 
            this.btnImport.BackColor = System.Drawing.Color.FromArgb(22, 163, 74);
            this.btnImport.FlatAppearance.BorderSize = 0;
            this.btnImport.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnImport.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
            this.btnImport.ForeColor = System.Drawing.Color.White;
            this.btnImport.Location = new System.Drawing.Point(18, 336);
            this.btnImport.Name = "btnImport";
            this.btnImport.Size = new System.Drawing.Size(270, 40);
            this.btnImport.TabIndex = 10;
            this.btnImport.Text = "XÁC NHẬN NHẬP KHO";
            this.btnImport.UseVisualStyleBackColor = false;
            this.btnImport.Click += new System.EventHandler(this.btnImport_Click);
            // 
            // lblSummary
            // 
            this.lblSummary.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular);
            this.lblSummary.ForeColor = System.Drawing.Color.FromArgb(71, 85, 105);
            this.lblSummary.Location = new System.Drawing.Point(18, 395);
            this.lblSummary.Name = "lblSummary";
            this.lblSummary.Size = new System.Drawing.Size(270, 80);
            this.lblSummary.TabIndex = 11;
            this.lblSummary.Text = "Tổng mặt hàng: 0\r\nSắp hết hàng: 0";
            // 
            // dgvInventory
            // 
            this.dgvInventory.AllowUserToAddRows = false;
            this.dgvInventory.AllowUserToDeleteRows = false;
            this.dgvInventory.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvInventory.BackgroundColor = System.Drawing.Color.White;
            this.dgvInventory.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.dgvInventory.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            this.colId,
            this.colName,
            this.colCategory,
            this.colStock,
            this.colUnit,
            this.colStatus});
            this.dgvInventory.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dgvInventory.Location = new System.Drawing.Point(0, 64);
            this.dgvInventory.MultiSelect = false;
            this.dgvInventory.Name = "dgvInventory";
            this.dgvInventory.ReadOnly = true;
            this.dgvInventory.RowHeadersVisible = false;
            this.dgvInventory.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvInventory.Size = new System.Drawing.Size(650, 496);
            this.dgvInventory.TabIndex = 2;
            this.dgvInventory.CellClick += new System.Windows.Forms.DataGridViewCellEventHandler(this.dgvInventory_CellClick);
            this.dgvInventory.RowPrePaint += new System.Windows.Forms.DataGridViewRowPrePaintEventHandler(this.dgvInventory_RowPrePaint);
            // 
            // colId
            // 
            this.colId.DataPropertyName = "Id";
            this.colId.FillWeight = 55F;
            this.colId.HeaderText = "Mã SP";
            this.colId.Name = "colId";
            this.colId.ReadOnly = true;
            // 
            // colName
            // 
            this.colName.DataPropertyName = "Name";
            this.colName.FillWeight = 155F;
            this.colName.HeaderText = "Tên sản phẩm";
            this.colName.Name = "colName";
            this.colName.ReadOnly = true;
            // 
            // colCategory
            // 
            this.colCategory.DataPropertyName = "Category";
            this.colCategory.FillWeight = 90F;
            this.colCategory.HeaderText = "Danh mục";
            this.colCategory.Name = "colCategory";
            this.colCategory.ReadOnly = true;
            // 
            // colStock
            // 
            this.colStock.DataPropertyName = "Stock";
            this.colStock.FillWeight = 65F;
            this.colStock.HeaderText = "Tồn kho";
            this.colStock.Name = "colStock";
            this.colStock.ReadOnly = true;
            // 
            // colUnit
            // 
            this.colUnit.DataPropertyName = "Unit";
            this.colUnit.FillWeight = 60F;
            this.colUnit.HeaderText = "ĐVT";
            this.colUnit.Name = "colUnit";
            this.colUnit.ReadOnly = true;
            // 
            // colStatus
            // 
            this.colStatus.DataPropertyName = "StockStatus";
            this.colStatus.FillWeight = 95F;
            this.colStatus.HeaderText = "Trạng thái";
            this.colStatus.Name = "colStatus";
            this.colStatus.ReadOnly = true;
            // 
            // FrmInventory
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(241, 245, 249);
            this.ClientSize = new System.Drawing.Size(960, 560);
            this.Controls.Add(this.dgvInventory);
            this.Controls.Add(this.grpImport);
            this.Controls.Add(this.pnlTop);
            this.KeyPreview = true;
            this.Name = "FrmInventory";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Q3 - Quản lý kho / Nhập hàng";
            this.Load += new System.EventHandler(this.FrmInventory_Load);
            this.KeyDown += new System.Windows.Forms.KeyEventHandler(this.FrmInventory_KeyDown);
            this.pnlTop.ResumeLayout(false);
            this.pnlTop.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numThreshold)).EndInit();
            this.grpImport.ResumeLayout(false);
            this.grpImport.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numImportQty)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.dgvInventory)).EndInit();
            this.ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel pnlTop;
        private System.Windows.Forms.Label lblHeader;
        private System.Windows.Forms.CheckBox chkLowStockOnly;
        private System.Windows.Forms.Label lblThreshold;
        private System.Windows.Forms.NumericUpDown numThreshold;
        private System.Windows.Forms.Button btnRefresh;
        private System.Windows.Forms.GroupBox grpImport;
        private System.Windows.Forms.Label lblSelectedId;
        private System.Windows.Forms.TextBox txtProductId;
        private System.Windows.Forms.Label lblSelectedName;
        private System.Windows.Forms.TextBox txtProductName;
        private System.Windows.Forms.Label lblCurrentStock;
        private System.Windows.Forms.TextBox txtCurrentStock;
        private System.Windows.Forms.Label lblImportQty;
        private System.Windows.Forms.NumericUpDown numImportQty;
        private System.Windows.Forms.Label lblNote;
        private System.Windows.Forms.TextBox txtNote;
        private System.Windows.Forms.Button btnImport;
        private System.Windows.Forms.Label lblSummary;
        private System.Windows.Forms.DataGridView dgvInventory;
        private System.Windows.Forms.DataGridViewTextBoxColumn colId;
        private System.Windows.Forms.DataGridViewTextBoxColumn colName;
        private System.Windows.Forms.DataGridViewTextBoxColumn colCategory;
        private System.Windows.Forms.DataGridViewTextBoxColumn colStock;
        private System.Windows.Forms.DataGridViewTextBoxColumn colUnit;
        private System.Windows.Forms.DataGridViewTextBoxColumn colStatus;
    }
}