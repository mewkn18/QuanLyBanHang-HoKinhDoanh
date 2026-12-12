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
using System.Text.Json;

namespace ClientManager
{
    public partial class FrmInventory :
        Form
    {
        // Đổi thành false để nối NetworkClient thật với Server
        private readonly bool _useMock = false;

        private List<InventoryItem> _items = new List<InventoryItem>();
        public FrmInventory()
        {
            InitializeComponent();
            AppSession.Client.PushMessageReceived += OnInventoryPushReceived;
        }
        private async void FrmInventory_Load(object sender, EventArgs e)
        {
            await LoadInventoryAsync();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            AppSession.Client.PushMessageReceived -= OnInventoryPushReceived;
            base.OnFormClosed(e);
        }

        private void OnInventoryPushReceived(Common.Message msg)
        {
            if (!string.Equals(msg.Type, "STOCK_UPDATED", StringComparison.OrdinalIgnoreCase))
                return;

            // Nếu Server gửi kèm productId và newStock thì cập nhật trực tiếp dòng đó
            if (TryParseStockUpdatedData(msg.Data, out int productId, out int newStock))
            {
                ApplyStockUpdatedFromServer(productId, newStock);
                return;
            }

            // Nếu Server chỉ gửi tín hiệu STOCK_UPDATED chung thì tải lại toàn bộ tồn kho
            if (!IsDisposed && IsHandleCreated)
            {
                BeginInvoke(new Action(async () =>
                {
                    await LoadInventoryAsync();
                }));
            }
        }

        private static bool TryParseStockUpdatedData(object? data, out int productId, out int newStock)
        {
            productId = 0;
            newStock = 0;

            if (data is not JsonElement el || el.ValueKind != JsonValueKind.Object)
                return false;

            bool hasId = TryGetIntProperty(el, out productId, "productId", "ProductId", "id", "Id");
            bool hasStock = TryGetIntProperty(el, out newStock, "newStock", "NewStock", "stock", "Stock");
            return hasId && hasStock;
        }

        private static bool TryGetIntProperty(JsonElement obj, out int value, params string[] names)
        {
            foreach (string name in names)
            {
                if (obj.TryGetProperty(name, out var prop) &&
                    prop.ValueKind == JsonValueKind.Number &&
                    prop.TryGetInt32(out value))
                {
                    return true;
                }
            }
            value = 0;
            return false;
        }
        // Phím tắt F3 để bật/tắt nhanh bộ lọc sản phẩm sắp hết hàng
        private void FrmInventory_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F3)
            {
                chkLowStockOnly.Checked = !chkLowStockOnly.Checked;
            }
        }

        private async Task LoadInventoryAsync()
        {
            btnRefresh.Enabled = false;
            try
            {
                _items = _useMock
                    ? await MockGetInventoryAsync()
                    : await SendGetInventoryAsync();

                ApplyFilterAndRefreshGrid();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi tải dữ liệu kho: " + ex.Message, "Q3 - Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnRefresh.Enabled = true;
            }
        }

        private void ApplyFilterAndRefreshGrid()
        {
            int threshold = (int)numThreshold.Value;

            foreach (var item in _items)
            {
                item.StockStatus = item.Stock == 0
                    ? "Hết hàng"
                    : (item.Stock <= threshold ? "Sắp hết hàng" : "Bình thường");
            }

            var displayList = chkLowStockOnly.Checked
                ? _items.Where(x => x.Stock <= threshold).ToList()
                : _items.ToList();

            dgvInventory.DataSource = null;
            dgvInventory.DataSource = displayList;

            int lowCount = _items.Count(x => x.Stock <= threshold);
            lblSummary.Text = $"Tổng mặt hàng: {_items.Count}\nSắp hết hàng (<= {threshold}): {lowCount}";
        }

        // Tô đỏ nhạt các dòng có tồn kho <= ngưỡng cảnh báo
        private void dgvInventory_RowPrePaint(object sender, DataGridViewRowPrePaintEventArgs e)
        {
            if (e.RowIndex < 0) return;

            if (dgvInventory.Rows[e.RowIndex].DataBoundItem is InventoryItem item)
            {
                int threshold = (int)numThreshold.Value;
                if (item.Stock <= threshold)
                {
                    dgvInventory.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
                    dgvInventory.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                }
                else
                {
                    dgvInventory.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.White;
                    dgvInventory.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Color.Black;
                }
            }
        }

        private void dgvInventory_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            if (dgvInventory.Rows[e.RowIndex].DataBoundItem is InventoryItem item)
            {
                txtProductId.Text = item.Id.ToString();
                txtProductName.Text = item.Name;
                txtCurrentStock.Text = $"{item.Stock} {item.Unit}";
            }
        }

        private void chkLowStockOnly_CheckedChanged(object sender, EventArgs e)
        {
            ApplyFilterAndRefreshGrid();
        }

        private void numThreshold_ValueChanged(object sender, EventArgs e)
        {
            ApplyFilterAndRefreshGrid();
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            await LoadInventoryAsync();
        }

        private async void btnImport_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(txtProductId.Text, out int productId) || productId <= 0)
            {
                MessageBox.Show("Vui lòng chọn một sản phẩm trong danh sách để nhập kho.",
                    "Q3 - Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int importQty = (int)numImportQty.Value;
            if (importQty <= 0)
            {
                MessageBox.Show("Số lượng nhập phải lớn hơn 0.", "Q3 - Cảnh báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string note = txtNote.Text.Trim();

            btnImport.Enabled = false;
            try
            {
                bool ok = _useMock
                    ? await MockImportStockAsync(productId, importQty, note)
                    : await SendImportStockAsync(productId, importQty, note);

                if (ok)
                {
                    var updated = _items.FirstOrDefault(x => x.Id == productId);
                    if (updated != null)
                    {
                        txtCurrentStock.Text = $"{updated.Stock} {updated.Unit}";
                    }

                    MessageBox.Show($"Đã nhập thêm {importQty} vào kho cho \"{txtProductName.Text}\"!",
                        "Q3 - Nhập kho thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    txtNote.Text = string.Empty;
                    ApplyFilterAndRefreshGrid();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi nhập kho: " + ex.Message, "Q3 - Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnImport.Enabled = true;
            }
        }

        /// <summary>
        /// Hàm public để MainForm gọi khi Server đẩy tin STOCK_UPDATED (sau khi POS bán hàng)
        /// </summary>
        public void ApplyStockUpdatedFromServer(int productId, int newStock)
        {
            if (IsDisposed || !IsHandleCreated) return;

            BeginInvoke(new Action(() =>
            {
                var target = _items.FirstOrDefault(x => x.Id == productId);
                if (target != null)
                {
                    target.Stock = newStock;
                    if (txtProductId.Text == productId.ToString())
                    {
                        txtCurrentStock.Text = $"{target.Stock} {target.Unit}";
                    }
                    ApplyFilterAndRefreshGrid();
                }
            }));
        }

        // ======================== MOCK DATA (CHẠY TEST ĐỘC LẬP) ========================
        private async Task<List<InventoryItem>> MockGetInventoryAsync()
        {
            await Task.Delay(150);
            if (_items.Count > 0) return _items;

            return new List<InventoryItem>
            {
                new InventoryItem { Id = 1, Name = "Cà phê sữa đá", Category = "Đồ uống", Stock = 50, Unit = "Ly" },
                new InventoryItem { Id = 2, Name = "Trà đào cam sả", Category = "Đồ uống", Stock = 8, Unit = "Ly" },
                new InventoryItem { Id = 3, Name = "Bánh mì ốp la", Category = "Đồ ăn", Stock = 15, Unit = "Ổ" },
                new InventoryItem { Id = 4, Name = "Nước suối Aquafina", Category = "Nước đóng chai", Stock = 5, Unit = "Chai" },
                new InventoryItem { Id = 5, Name = "Sữa đặc Ông Thọ", Category = "Nguyên liệu", Stock = 0, Unit = "Lon" }
            };
        }

        private async Task<bool> MockImportStockAsync(int productId, int qty, string note)
        {
            await Task.Delay(150);
            var item = _items.FirstOrDefault(x => x.Id == productId);
            if (item != null)
            {
                item.Stock += qty;
            }
            return true;
        }

        // ======================== NỐI SERVER THẬT (GET_PRODUCTS / IMPORT_STOCK) ========================
        private sealed record ProductListPayload(List<ServerProductDto>? Items);
        private sealed record ServerProductDto(
            int ProductId,
            string? Barcode,
            string Name,
            string Unit,
            decimal ImportPrice,
            decimal Price,
            int Stock,
            int MinStock,
            bool IsDiscontinued);

        private sealed record ImportStockResponse(int ProductId, string? Name, int AddedQty, int NewStock, decimal ImportPrice);

        private async Task<List<InventoryItem>> SendGetInventoryAsync()
        {
            Common.Message resp = await AppSession.Client.SendRequestAsync(
                MessageTypes.GetProducts,
                new { includeInactive = false });

            EnsureSuccess(resp, "Không tải được dữ liệu tồn kho.");

            var payload = resp.GetData<ProductListPayload>();
            return (payload?.Items ?? new List<ServerProductDto>())
                .Select(p => new InventoryItem
                {
                    Id = p.ProductId,
                    Name = p.Name,
                    Category = p.Barcode ?? string.Empty,
                    Stock = p.Stock,
                    Unit = p.Unit
                })
                .ToList();
        }

        private async Task<bool> SendImportStockAsync(int productId, int qty, string note)
        {
            Common.Message resp = await AppSession.Client.SendRequestAsync(
                MessageTypes.ImportStock,
                new { productId, quantity = qty, note });

            EnsureSuccess(resp, "Không nhập kho được.");

            var data = resp.GetData<ImportStockResponse>();
            var target = _items.FirstOrDefault(x => x.Id == productId);
            if (target != null)
            {
                target.Stock = data?.NewStock ?? (target.Stock + qty);
            }
            return true;
        }

        private static void EnsureSuccess(Common.Message resp, string fallback)
        {
            if (resp.Type == MessageTypes.Error)
            {
                string msg = fallback;
                if (resp.Data is { ValueKind: JsonValueKind.Object } obj &&
                    obj.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                {
                    msg = m.GetString() ?? fallback;
                }
                throw new InvalidOperationException(msg);
            }
        }
    }



    public class InventoryItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int Stock { get; set; }
        public string Unit { get; set; } = string.Empty;
        public string StockStatus { get; set; } = string.Empty;
    }
}

