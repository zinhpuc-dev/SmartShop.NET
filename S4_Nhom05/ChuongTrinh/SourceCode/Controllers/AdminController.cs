using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;
using SmartShop.Business.Services;
using SmartShop.Web.Models;

namespace SmartShop.Web.Controllers;

[Route("Admin")]
[Authorize(Roles = AccountRoles.Admin)]
public sealed class AdminController(CatalogService catalog, IAdminRepository adminData) : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        ViewBag.CustomerCount = adminData.CountCustomers();
        ViewBag.PendingOrderCount = adminData.CountPendingOrders();
        return View(catalog.GetProducts());
    }

    [HttpGet("Products")]
    public IActionResult Products(string? q)
    {
        ViewBag.Query = q;
        var products = catalog.GetProducts(q);
        if (!string.IsNullOrWhiteSpace(q))
            products = products.Where(p => p.Code.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) || p.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        return View(products);
    }

    [HttpGet("Customers")]
    public IActionResult Customers() => Section("Tài khoản khách hàng", "Tra cứu tài khoản và trạng thái khóa/mở khóa.",
        ["Mã khách", "Họ tên", "Email", "Trạng thái"], adminData.GetCustomers());

    [HttpGet("Orders")]
    public IActionResult Orders() => Section("Quản lý đơn hàng", "Duyệt đơn, theo dõi phương thức thanh toán và trạng thái đơn.",
        ["Mã đơn", "Khách hàng", "Thanh toán", "Trạng thái", "Ngày đặt"], adminData.GetOrders());

    [HttpGet("Inventory")]
    public IActionResult Inventory()
    {
        var products = catalog.GetProducts();
        return Section("Tồn kho", "Số lượng tồn hiện tại đọc từ bảng Products trong SmartShop.",
            ["Mã sản phẩm", "Sản phẩm", "Tồn hiện tại", "Tình trạng"],
            products.Select(p => new[] { p.Code, p.Name, p.Stock.ToString(), p.Stock < 10 ? "Sắp hết" : "Còn hàng" }).ToArray(),
            [("Mặt hàng", products.Count.ToString(), "Đọc từ SQL Server")]);
    }

    [HttpGet("Receipts")]
    public IActionResult Receipts() => Section("Phiếu nhập hàng", "Phiếu nhập và chi phí theo dữ liệu đã ghi nhận trong SQL Server.",
        ["Mã phiếu", "Nhà cung cấp", "Ngày nhập", "Tổng chi phí", "Trạng thái"], adminData.GetReceipts());

    [HttpGet("Adjustments")]
    public IActionResult Adjustments() => Section("Điều chỉnh tồn kho", "Lịch sử điều chỉnh theo số kiểm kê thực tế và lý do.",
        ["Mã phiếu", "Sản phẩm", "Tồn hệ thống", "Tồn kiểm kê", "Thay đổi", "Lý do"], adminData.GetAdjustments());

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
        View("Section", new AdminSectionViewModel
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
}
