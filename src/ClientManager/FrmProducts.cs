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
    public partial class FrmProducts : Form
    {
        private readonly bool _useMock = false;

        private List<ProductItem> _allProducts = new List<ProductItem>();
        public FrmProducts()
        {
            InitializeComponent();
        }

        private async void FrmProducts_Load(object sender, EventArgs e)
        {
            colPrice.DefaultCellStyle.Format = "N0";
            await LoadProductsAsync();
        }

        // Hỗ trợ nhấn phím tắt F2 trên bàn phím để xóa sản phẩm đang chọn
        private void FrmProducts_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F2)
            {
                btnDelete.PerformClick();
            }
        }

        private async Task LoadProductsAsync()
        {
            btnRefresh.Enabled = false;
            try
            {
                _allProducts = _useMock
                    ? await MockGetProductsAsync()
                    : await SendGetProductsAsync();

                BindGrid(_allProducts);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi tải danh sách sản phẩm: " + ex.Message, "Q2 - Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnRefresh.Enabled = true;
            }
        }

        private void BindGrid(List<ProductItem> list)
        {
            dgvProducts.DataSource = null;
            dgvProducts.DataSource = list;
        }

        private void dgvProducts_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            if (dgvProducts.Rows[e.RowIndex].DataBoundItem is ProductItem item)
            {
                txtId.Text = item.Id.ToString();
                txtName.Text = item.Name;
                txtCategory.Text = item.Category;
                numPrice.Value = item.Price;
                numStock.Value = item.Stock;
                txtUnit.Text = item.Unit;
            }
        }

        private void btnAddNew_Click(object sender, EventArgs e)
        {
            ClearInputs();
            txtName.Focus();
        }

        private void ClearInputs()
        {
            txtId.Text = string.Empty;
            txtName.Text = string.Empty;
            txtCategory.Text = string.Empty;
            numPrice.Value = 0;
            numStock.Value = 0;
            txtUnit.Text = "Cái";
        }

        private async void btnSave_Click(object sender, EventArgs e)
        {
            string name = txtName.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("Tên sản phẩm không được để trống.", "Q2 - Cảnh báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtName.Focus();
                return;
            }

            int.TryParse(txtId.Text, out int id);
            var product = new ProductItem
            {
                Id = id, // Id == 0 là thêm mới; Id > 0 là cập nhật
                Name = name,
                Category = txtCategory.Text.Trim(),
                Price = numPrice.Value,
                Stock = (int)numStock.Value,
                Unit = string.IsNullOrWhiteSpace(txtUnit.Text) ? "Cái" : txtUnit.Text.Trim()
            };

            btnSave.Enabled = false;
            try
            {
                bool ok = _useMock
                    ? await MockSaveProductAsync(product)
                    : await SendSaveProductAsync(product);

                if (ok)
                {
                    MessageBox.Show(id == 0 ? "Đã thêm sản phẩm mới!" : "Đã cập nhật sản phẩm!",
                        "Q2 - Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ClearInputs();
                    BindGrid(_allProducts);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi lưu sản phẩm: " + ex.Message, "Q2 - Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnSave.Enabled = true;
            }
        }

        private async void btnDelete_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(txtId.Text, out int id) || id <= 0)
            {
                MessageBox.Show("Vui lòng chọn một sản phẩm trong bảng để xóa.", "Q2 - Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show($"Bạn có chắc muốn xóa sản phẩm \"{txtName.Text}\" (Mã: {id})?",
                "Xác nhận xóa (F2)", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            btnDelete.Enabled = false;
            try
            {
                bool ok = _useMock
                    ? await MockDeleteProductAsync(id)
                    : await SendDeleteProductAsync(id);

                if (ok)
                {
                    MessageBox.Show("Đã xóa sản phẩm!", "Q2 - Thành công",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ClearInputs();
                    BindGrid(_allProducts);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi xóa sản phẩm: " + ex.Message, "Q2 - Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnDelete.Enabled = true;
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            FilterProducts();
        }

        private void btnSearch_Click(object sender, EventArgs e)
        {
            FilterProducts();
        }

        private void FilterProducts()
        {
            string keyword = txtSearch.Text.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(keyword))
            {
                BindGrid(_allProducts);
                return;
            }

            var filtered = _allProducts
                .Where(p => p.Name.ToLowerInvariant().Contains(keyword)
                         || p.Category.ToLowerInvariant().Contains(keyword)
                         || p.Id.ToString().Contains(keyword))
                .ToList();

            BindGrid(filtered);
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            txtSearch.Text = string.Empty;
            await LoadProductsAsync();
        }

        // ======================== MOCK DATA (CHẠY TEST ĐỘC LẬP) ========================
        private async Task<List<ProductItem>> MockGetProductsAsync()
        {
            await Task.Delay(150);
            if (_allProducts.Count > 0) return _allProducts;

            return new List<ProductItem>
            {
                new ProductItem { Id = 1, Name = "Cà phê sữa đá", Category = "Đồ uống", Price = 25000, Stock = 50, Unit = "Ly" },
                new ProductItem { Id = 2, Name = "Trà đào cam sả", Category = "Đồ uống", Price = 32000, Stock = 8, Unit = "Ly" },
                new ProductItem { Id = 3, Name = "Bánh mì ốp la", Category = "Đồ ăn", Price = 20000, Stock = 15, Unit = "Ổ" },
                new ProductItem { Id = 4, Name = "Nước suối Aquafina", Category = "Nước đóng chai", Price = 10000, Stock = 5, Unit = "Chai" }
            };
        }

        private async Task<bool> MockSaveProductAsync(ProductItem item)
        {
            await Task.Delay(150);
            if (item.Id == 0)
            {
                item.Id = _allProducts.Count == 0 ? 1 : _allProducts.Max(x => x.Id) + 1;
                _allProducts.Add(item);
            }
            else
            {
                var existing = _allProducts.FirstOrDefault(x => x.Id == item.Id);
                if (existing != null)
                {
                    existing.Name = item.Name;
                    existing.Category = item.Category;
                    existing.Price = item.Price;
                    existing.Stock = item.Stock;
                    existing.Unit = item.Unit;
                }
            }
            return true;
        }

        private async Task<bool> MockDeleteProductAsync(int id)
        {
            await Task.Delay(150);
            var target = _allProducts.FirstOrDefault(x => x.Id == id);
            if (target != null)
            {
                _allProducts.Remove(target);
            }
            return true;
        }

        // ======================== NỐI SERVER THẬT (GET_PRODUCTS / SAVE_PRODUCT / DELETE_PRODUCT) ========================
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

        private async Task<List<ProductItem>> SendGetProductsAsync()
        {
            Common.Message resp = await AppSession.Client.SendRequestAsync(
                MessageTypes.GetProducts,
                new { includeInactive = false });

            EnsureSuccess(resp, "Không tải được danh sách sản phẩm.");

            var payload = resp.GetData<ProductListPayload>();
            return (payload?.Items ?? new List<ServerProductDto>())
                .Select(p => new ProductItem
                {
                    Id = p.ProductId,
                    Name = p.Name,
                    Category = p.Barcode ?? string.Empty,
                    Price = p.Price,
                    Stock = p.Stock,
                    Unit = p.Unit
                })
                .ToList();
        }

        private async Task<bool> SendSaveProductAsync(ProductItem item)
        {
            var payload = new
            {
                productId = item.Id > 0 ? item.Id : (int?)null,
                barcode = string.IsNullOrWhiteSpace(item.Category) ? null : item.Category,
                name = item.Name,
                unit = item.Unit,
                importPrice = item.Price,
                price = item.Price,
                stock = item.Stock,
                minStock = 0,
                isDiscontinued = false
            };

            Common.Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.SaveProduct, payload);
            EnsureSuccess(resp, "Không lưu được sản phẩm.");

            _allProducts = await SendGetProductsAsync();
            return true;
        }

        private async Task<bool> SendDeleteProductAsync(int id)
        {
            Common.Message resp = await AppSession.Client.SendRequestAsync(
                MessageTypes.DeleteProduct,
                new { productId = id });

            EnsureSuccess(resp, "Không xóa được sản phẩm.");

            _allProducts = await SendGetProductsAsync();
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

    // Model tạm để Form chạy độc lập; sau này có thể thay bằng Product DTO trong project Common
    public class ProductItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public string Unit { get; set; } = string.Empty;
    }
}

