using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;
using SmartShop.Business.Services;
using SmartShop.Web.Models;

// Mục đích: Điều phối nghiệp vụ Admin: sản phẩm, khách hàng, đơn hàng, kho và báo cáo.
namespace SmartShop.Web.Controllers;

[Route("Admin")]
[Authorize(AuthenticationSchemes = AuthenticationSchemes.Admin, Roles = AccountRoles.Admin)]
public sealed class AdminController(CatalogService catalog, IAdminRepository adminData) : Controller
{
    [HttpGet("")]
    // Giải thích: Chuẩn bị dữ liệu cho trang tổng quan.
    public IActionResult Index()
    {
        ViewBag.CustomerCount = adminData.CountCustomers();
        ViewBag.PendingOrderCount = adminData.CountPendingOrders();
        var stats = adminData.GetOverviewStats();
        ViewBag.MonthRevenue = stats.Revenue;
        ViewBag.CompletedOrdersMonth = stats.CompletedOrders;
        ViewBag.PendingReceipts = stats.PendingReceipts;
        ViewBag.LockedCustomers = stats.LockedCustomers;
        return View("TongQuan", catalog.GetProducts().OrderBy(product => product.Stock).ThenBy(product => product.Name).ToArray());
    }

    [HttpGet("Products")]
    // Giải thích: Tìm kiếm hoặc lọc sản phẩm theo từ khóa, danh mục, giá và tồn kho.
    public IActionResult Products(string? q)
    {
        ViewBag.Query = q;
        ViewBag.Categories = adminData.GetCategories();
        var products = catalog.GetProductsForAdmin(q);
        if (!string.IsNullOrWhiteSpace(q))
            products = products.Where(p => p.Code.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) || p.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        return View("SanPham", products);
    }

    [HttpPost("Products/Create")]
    [ValidateAntiForgeryToken]
    // Giải thích: Tạo sản phẩm mới sau khi kiểm tra danh mục và giá.
    public IActionResult CreateProduct(string name, string category, decimal listPrice, decimal adjustmentPercent, string? description)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 160 || listPrice < 0 || adjustmentPercent < -100 || adjustmentPercent > 10000)
            TempData["AdminError"] = "Nhập tên sản phẩm, giá niêm yết và phần trăm hợp lệ (từ -100% đến 10.000%).";
        else try { var salePrice = Math.Round(listPrice * (1 + adjustmentPercent / 100m), 2, MidpointRounding.AwayFromZero); var code = adminData.CreateProduct(name.Trim(), category, listPrice, salePrice, description?.Trim()); LogAction("Sản phẩm", code ?? "", "Thêm sản phẩm", "Chưa tồn tại", "Đang bán", $"Niêm yết {listPrice:N0} ₫; bán {salePrice:N0} ₫"); TempData["AdminNotice"] = $"Đã thêm sản phẩm {code}; giá bán {salePrice:N0} ₫. Tồn kho khởi tạo bằng 0."; }
        catch (Microsoft.Data.SqlClient.SqlException) { TempData["AdminError"] = "Không thêm được sản phẩm. Kiểm tra danh mục và dữ liệu nhập."; }
        return RedirectToAction(nameof(Products));
    }

    [HttpPost("Products/Update")]
    [ValidateAntiForgeryToken]
    // Giải thích: Cập nhật thông tin và giá sản phẩm hiện có.
    public IActionResult UpdateProduct(string productCode, string name, string category, decimal listPrice, decimal adjustmentPercent, string? description)
    {
        if (listPrice < 0 || adjustmentPercent < -100 || adjustmentPercent > 10000) { TempData["AdminError"] = "Giá niêm yết hoặc phần trăm điều chỉnh không hợp lệ."; return RedirectToAction(nameof(Products)); }
        try { var salePrice = Math.Round(listPrice * (1 + adjustmentPercent / 100m), 2, MidpointRounding.AwayFromZero); var ok = adminData.UpdateProduct(productCode, name.Trim(), category, listPrice, salePrice, description?.Trim()); if (ok) LogAction("Sản phẩm", productCode, "Cập nhật sản phẩm", "Thông tin trước đó", "Thông tin mới", $"Niêm yết {listPrice:N0} ₫; bán {salePrice:N0} ₫"); TempData[ok ? "AdminNotice" : "AdminError"] = ok ? $"Đã cập nhật sản phẩm; giá bán mới {salePrice:N0} ₫." : "Không tìm thấy sản phẩm hoặc danh mục."; }
        catch (Microsoft.Data.SqlClient.SqlException) { TempData["AdminError"] = "Không cập nhật được sản phẩm. Hãy kiểm tra thông tin."; }
        return RedirectToAction(nameof(Products));
    }

    [HttpPost("Products/Status")]
    [ValidateAntiForgeryToken]
    public IActionResult SetProductStatus(string productCode, bool active)
    {
        try
        {
            var changed = adminData.SetProductActive(productCode, active);
            if (changed)
                LogAction("Sản phẩm", productCode, active ? "Mở bán sản phẩm" : "Ngừng bán sản phẩm",
                    active ? "Ngừng bán" : "Đang bán", active ? "Đang bán" : "Ngừng bán", "Xóa mềm; dữ liệu lịch sử vẫn được giữ.");
            TempData[changed ? "AdminNotice" : "AdminError"] = changed
                ? (active ? "Đã mở bán lại sản phẩm." : "Đã ngừng bán sản phẩm; sản phẩm không còn xuất hiện với khách hàng.")
                : "Không tìm thấy sản phẩm.";
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            TempData["AdminError"] = "Không thể thay đổi trạng thái sản phẩm.";
        }
        return RedirectToAction(nameof(Products));
    }

    [HttpGet("Customers")]
    public IActionResult Customers() => View("KhachHang", adminData.GetCustomers());

    [HttpGet("History")]
    public IActionResult History() => Section("Lịch sử thao tác", "Nhật ký chỉ ghi thêm; thao tác từ chối, hủy và thay đổi trạng thái được giữ để tra cứu.",
        ["Thời gian", "Người thao tác", "Loại", "Mã đối tượng", "Thao tác", "Trạng thái trước", "Trạng thái sau", "Ghi chú"], adminData.GetAuditHistory());


    [HttpGet("Orders")]
    // Giải thích: Tải lịch sử đơn và bộ lọc của khách hiện tại.
    public IActionResult Orders() => Section("Quản lý đơn hàng", "Duyệt đơn, theo dõi phương thức thanh toán và trạng thái đơn.",
        ["Mã đơn", "Khách hàng", "Thanh toán", "Trạng thái", "Ngày đặt", "Tổng tiền"], adminData.GetOrders());

    [HttpGet("Orders/Details/{orderCode}")]
    public IActionResult OrderDetails(string orderCode)
    {
        var order = adminData.GetOrderDetails(orderCode);
        return order is null ? NotFound() : View("ChiTietDonHang", order);
    }

    [HttpGet("Inventory")]
    public IActionResult Inventory() => View("KhoHang", adminData.GetInventory());

    [HttpGet("Receipts")]
    public IActionResult Receipts()
    {
        ViewBag.Suppliers = adminData.GetSuppliers();
        ViewBag.Products = adminData.GetInventory();
        ViewBag.RequestKey = Guid.NewGuid();
        return Section("Phiếu nhập hàng", "Ghi nhận hàng từ nhà cung cấp; tồn kho và lịch sử biến động được lưu cùng giao dịch.",
            ["Mã phiếu", "Nhà cung cấp", "Ngày nhập", "Tổng chi phí", "Trạng thái", "Chi tiết hàng nhập"], adminData.GetReceipts());
    }

    [HttpGet("Adjustments")]
    public IActionResult Adjustments() => Section("Điều chỉnh tồn kho", "Lịch sử điều chỉnh theo số kiểm kê thực tế và lý do.",
        ["Mã phiếu", "Sản phẩm", "Tồn hệ thống", "Tồn kiểm kê", "Thay đổi", "Lý do"], adminData.GetAdjustments());


    [HttpPost("Customers/Lock")]
    [ValidateAntiForgeryToken]
    public IActionResult SetCustomerLock(string customerCode, bool locked)
    {
        var changed = adminData.SetCustomerLocked(customerCode, locked);
        if (changed) LogAction("Khách hàng", customerCode, locked ? "Khóa tài khoản" : "Mở khóa tài khoản", locked ? "Hoạt động" : "Đang khóa", locked ? "Đang khóa" : "Hoạt động", null);
        TempData[changed ? "AdminNotice" : "AdminError"] = changed
            ? (locked ? $"Đã khóa tài khoản {customerCode}; trạng thái đã cập nhật." : $"Đã mở khóa tài khoản {customerCode}; trạng thái đã cập nhật.")
            : "Không tìm thấy tài khoản khách hàng.";
        return RedirectToAction(nameof(Customers));
    }

    [HttpPost("Receipts")]
    [ValidateAntiForgeryToken]
    public IActionResult CreateReceipt(Guid requestKey, string supplierCode, string productCode, int quantity, decimal unitCost, DateTime receivedAt)
    {
        if (quantity <= 0 || unitCost < 0 || receivedAt > DateTime.Now)
        {
            TempData["AdminError"] = "Vui lòng nhập số lượng dương, đơn giá không âm và ngày nhập hợp lệ.";
            return RedirectToAction(nameof(Receipts));
        }
        try
        {
            var code = adminData.RecordReceipt(requestKey, supplierCode.Trim(), productCode.Trim(), quantity, unitCost, receivedAt);
            LogAction("Phiếu nhập", code ?? "", "Ghi nhận phiếu nhập", "Chưa có", "Hoàn thành", $"{productCode}, SL {quantity}, giá nhập {unitCost:N0} ₫; tồn kho đã tăng trong cùng giao dịch.");
            TempData["AdminNotice"] = $"Đã ghi nhận phiếu nhập {code}; tồn kho đã tăng trong cùng giao dịch.";
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            TempData["AdminError"] = "Không thể ghi phiếu nhập. Hãy kiểm tra mã nhà cung cấp, mã sản phẩm và tải lại trang.";
        }
        return RedirectToAction(nameof(Receipts));
    }

    [HttpPost("Receipts/Review")]
    [ValidateAntiForgeryToken]
    // Giải thích: Duyệt hoặc từ chối phiếu nhập đang chờ.
    public IActionResult ReviewReceipt(string receiptCode, bool approve)
    {
        try { var ok = adminData.ReviewReceipt(receiptCode, approve); if (ok) LogAction("Phiếu nhập", receiptCode, approve ? "Duyệt phiếu" : "Từ chối phiếu", "Chờ duyệt", approve ? "Hoàn thành" : "Từ chối", approve ? "Đã cộng tồn kho." : "Phiếu vẫn được giữ; không cộng tồn."); TempData[ok ? "AdminNotice" : "AdminError"] = ok ? (approve ? $"Đã duyệt phiếu {receiptCode}; tồn kho đã tăng." : $"Đã từ chối phiếu {receiptCode}; phiếu vẫn được lưu trong lịch sử.") : "Phiếu không còn chờ duyệt."; }
        catch (Microsoft.Data.SqlClient.SqlException) { TempData["AdminError"] = "Không thể xử lý phiếu nhập."; }
        return RedirectToAction(nameof(Receipts));
    }

    [HttpPost("Orders/Action")]
    [ValidateAntiForgeryToken]
    public IActionResult OrderAction(string orderCode, string operation, string? bankReference, string? refundReference, bool confirmCodPayment = false)
    {
        try
        {
            switch (operation)
            {
                case "approve": adminData.ApproveOrder(orderCode, bankReference); break;
                case "ship": adminData.StartShipping(orderCode); break;
                case "complete": adminData.CompleteOrder(orderCode, confirmCodPayment); break;
                case "fail": adminData.FailOrder(orderCode); break;
                case "cancel": adminData.CancelPendingOrder(orderCode, refundReference); break;
                case "reject-cancellation": adminData.RejectCancellationRequest(orderCode); break;
                case "reject": adminData.RejectPendingOrder(orderCode); break;
                case "restock": adminData.RestockFailedOrder(orderCode); break;
                default: throw new ArgumentException("Thao tác đơn hàng không hợp lệ.");
            }
            var (from, to, details) = operation switch
            {
                "approve" => ("Chờ duyệt", "Đã duyệt", $"Thanh toán: {bankReference ?? "COD"}"),
                "ship" => ("Đã duyệt", "Đang giao", "Đã trừ tồn kho"),
                "complete" => ("Đang giao", "Hoàn thành", confirmCodPayment ? "Đã xác nhận thu COD" : "Đã hoàn tất giao hàng"),
                "fail" => ("Đang giao", "Giao thất bại", "Chờ xác nhận hàng nhận lại"),
                "cancel" => ("Chờ duyệt", "Đã hủy", string.IsNullOrWhiteSpace(refundReference) ? "Đơn được giữ trong lịch sử" : $"Đã hoàn tiền ngoài hệ thống; mã tham chiếu {refundReference.Trim()}"),
                "reject-cancellation" => ("Chờ duyệt (đã yêu cầu hủy)", "Chờ duyệt", "Admin từ chối yêu cầu hủy; đơn tiếp tục chờ duyệt"),
                "reject" => ("Chờ duyệt", "Đã hủy", "Admin từ chối đơn chưa thanh toán"),
                "restock" => ("Giao thất bại", "Đã nhận lại hàng", "Đã cộng lại tồn kho"),
                _ => ("", "", "")
            };
            var actionName = operation switch { "approve" => "Duyệt đơn", "ship" => "Bắt đầu giao", "complete" => "Hoàn tất đơn", "fail" => "Giao thất bại", "cancel" => "Duyệt yêu cầu hủy", "reject-cancellation" => "Từ chối yêu cầu hủy", "reject" => "Từ chối đơn", "restock" => "Nhận lại hàng", _ => operation };
            LogAction("Đơn hàng", orderCode, actionName, from, to, details);
            TempData["AdminNotice"] = operation == "reject-cancellation"
                ? $"Đã từ chối yêu cầu hủy đơn {orderCode}; đơn tiếp tục chờ duyệt."
                : operation == "cancel"
                    ? $"Đã duyệt yêu cầu hủy đơn {orderCode}."
                    : $"Đã cập nhật đơn {orderCode}.";
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) { TempData["AdminError"] = exception.Number switch { 51021 => "Tồn kho không đủ để giao đơn này.", 51026 => "Đơn chưa có yêu cầu hủy đang chờ duyệt.", 51027 => "Nhập mã tham chiếu hoàn tiền trước khi chốt hủy.", 51028 => "Mã giao dịch này đã được dùng cho đơn khác.", _ => "Thao tác không phù hợp với trạng thái đơn hiện tại." }; }
        return RedirectToAction(nameof(Orders));
    }

    [HttpPost("Inventory/Adjust")]
    [ValidateAntiForgeryToken]
    public IActionResult AdjustInventory(Guid requestKey, string productCode, int countedQuantity, int stockBefore, string reason, string expectedVersion)
    {
        if (countedQuantity < 0 || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 300)
        {
            TempData["AdminError"] = "Số kiểm kê phải không âm và lý do cần có tối đa 300 ký tự.";
            return RedirectToAction(nameof(Inventory));
        }
        try
        {
            var success = adminData.AdjustStock(requestKey, productCode.Trim(), countedQuantity, reason.Trim(), Convert.FromBase64String(expectedVersion));
            if (success) LogAction("Tồn kho", productCode, "Điều chỉnh kiểm kê", stockBefore.ToString(), countedQuantity.ToString(), reason.Trim());
            TempData[success ? "AdminNotice" : "AdminError"] = success
                ? "Đã điều chỉnh tồn kho theo số kiểm kê."
                : "Số kiểm kê trùng với tồn hiện tại; không phát sinh điều chỉnh.";
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number == 50013)
        {
            TempData["AdminError"] = "Tồn kho đã thay đổi trong lúc kiểm kê. Hãy tải lại số tồn rồi kiểm tra lại.";
        }
        catch (Exception exception) when (exception is FormatException or Microsoft.Data.SqlClient.SqlException)
        {
            TempData["AdminError"] = "Không thể điều chỉnh tồn kho. Hãy tải lại dữ liệu và thử lại.";
        }
        return RedirectToAction(nameof(Inventory));
    }

    [HttpGet("Revenue")]
    public IActionResult Revenue(DateOnly? from, DateOnly? to)
    {
        var range = ResolveRange(from, to);
        var totals = adminData.GetRevenue(range.From, range.To);
        return Report("Doanh thu", "Tổng giá trị chi tiết của các đơn hàng hoàn thành trong kỳ.", totals,
            range.From, range.To, "Đơn hoàn thành");
    }

    [HttpGet("PurchaseCosts")]
    public IActionResult PurchaseCosts(DateOnly? from, DateOnly? to)
    {
        var range = ResolveRange(from, to);
        var totals = adminData.GetPurchaseCosts(range.From, range.To);
        return Report("Chi phí nhập hàng", "Tổng giá trị chi tiết của các phiếu nhập đã hoàn thành trong kỳ.", totals,
            range.From, range.To, "Phiếu nhập hoàn thành");
    }

    [HttpGet("Difference")]
    public IActionResult Difference(DateOnly? from, DateOnly? to)
    {
        var range = ResolveRange(from, to);
        var revenue = adminData.GetRevenue(range.From, range.To);
        var costs = adminData.GetPurchaseCosts(range.From, range.To);
        return Section("Chênh lệch thu–nhập", "Doanh thu đơn hoàn thành trừ giá trị phiếu nhập hoàn thành trong cùng kỳ. Đây không phải lợi nhuận.",
            ["Khoản mục", "Giá trị", "Cách tính"],
            [["Doanh thu đơn hoàn thành", Currency(revenue.Amount), "Tổng đơn Hoàn thành"], ["Giá trị nhập hàng", Currency(costs.Amount), "Tổng phiếu nhập Hoàn thành"], ["Chênh lệch thu–nhập", Currency(revenue.Amount - costs.Amount), "Doanh thu − giá trị nhập"]],
            [("Kỳ báo cáo", Period(range.From, range.To), "Đọc từ SQL Server")],
            range.From, range.To);
    }

    private IActionResult Report(string title, string description, AdminReportTotals totals, DateOnly from, DateOnly to, string countLabel) =>
        Section(title, description, ["Chỉ số", "Giá trị"], [[title, Currency(totals.Amount)]],
            [("Kỳ báo cáo", Period(from, to), "Đọc từ SQL Server"), (countLabel, totals.RecordCount.ToString(), "Bản ghi hoàn thành")], from, to);

    private IActionResult Section(string title, string description, string[] columns, IEnumerable<string[]> rows,
        (string Label, string Value, string Note)[]? metrics = null, DateOnly? from = null, DateOnly? to = null) =>
        View("Muc", new AdminSectionViewModel
        {
            Title = title,
            Description = description,
            Columns = columns,
            Rows = rows.ToArray(),
            Metrics = metrics ?? [],
            Notice = "Dữ liệu đang được đọc từ database SmartShop trên SQL Server.",
            From = from?.ToString("yyyy-MM-dd"),
            To = to?.ToString("yyyy-MM-dd")
        });

    private static (DateOnly From, DateOnly To) ResolveRange(DateOnly? from, DateOnly? to)
    {
        var end = to ?? DateOnly.FromDateTime(DateTime.Today);
        var start = from ?? end.AddDays(-29);
        return start <= end ? (start, end) : (end, start);
    }

    private static string Period(DateOnly from, DateOnly to) => $"{from:dd/MM/yyyy} – {to:dd/MM/yyyy}";
    private static string Currency(decimal amount) => $"{amount.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))} ₫";

    private void LogAction(string entityType, string entityCode, string action, string fromState, string toState, string? details) =>
        adminData.LogAdminAction(User.Identity?.Name ?? "Admin", entityType, entityCode, action, fromState, toState, details);
}
