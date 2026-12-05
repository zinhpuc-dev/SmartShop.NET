using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;
using SmartShop.Business.Services;
using SmartShop.Web.Models;

// Mục đích: Điều phối các trang khách hàng: sản phẩm, hồ sơ, địa chỉ, giỏ hàng và đơn hàng.
namespace SmartShop.Web.Controllers;

public sealed class HomeController(CatalogService catalog, ICustomerCommerceRepository customerCommerce) : Controller
{

    // Giải thích: Chuẩn bị dữ liệu cho trang tổng quan.
    public IActionResult Index() => View("TrangChu", catalog.GetProducts());
    // Giải thích: Tìm kiếm hoặc lọc sản phẩm theo từ khóa, danh mục, giá và tồn kho.
    public IActionResult Products(string? q, string? category, decimal? minPrice, decimal? maxPrice, bool inStock = false)
    {
        if (minPrice < 0 || maxPrice < 0 || minPrice is not null && maxPrice is not null && minPrice > maxPrice)
        {
            ViewBag.FilterError = "Khoảng giá chưa hợp lệ. Hãy kiểm tra giá thấp nhất và cao nhất.";
            minPrice = null;
            maxPrice = null;
        }
        ViewBag.Query = q;
        ViewBag.Category = category;
        ViewBag.MinPrice = minPrice;
        ViewBag.MaxPrice = maxPrice;
        ViewBag.InStock = inStock;
        ViewBag.Categories = catalog.GetProducts().Select(product => product.Category).Distinct().OrderBy(value => value).ToArray();
        return View("SanPham", catalog.GetProducts(q, category, minPrice, maxPrice, inStock));
    }

    // Giải thích: Tìm sản phẩm theo mã và trả trang chi tiết hoặc 404.
    public IActionResult Detail(string id) => catalog.GetProduct(id) is { } product ? View("ChiTietSanPham", product) : NotFound();

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    // Giải thích: Tải giỏ hàng, hồ sơ và địa chỉ giao hàng cho trang thanh toán.
    public IActionResult Cart()
    {
        var profile = customerCommerce.GetProfile(CurrentAccountId());
        if (profile is null) return Forbid();
        var addresses = customerCommerce.GetAddresses(CurrentAccountId());
        var selected = addresses.FirstOrDefault(address => address.IsDefault) ?? addresses.FirstOrDefault();
        return View("GioHang", new CartPageViewModel
        {
            Items = customerCommerce.GetCart(CurrentAccountId()),
            Addresses = addresses,
            SelectedAddressId = selected?.AddressId,
            RecipientName = selected?.RecipientName ?? profile.FullName,
            Phone = selected?.Phone ?? profile.Phone,
            AddressLine = selected?.AddressLine ?? string.Empty,
            Ward = selected?.Ward,
            District = selected?.District ?? string.Empty,
            City = selected?.City ?? string.Empty,
            RequestKey = Guid.NewGuid()
        });
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    // Giải thích: Đọc hoặc cập nhật hồ sơ; kiểm tra phiên bản để tránh ghi đè dữ liệu mới.
    public IActionResult Profile()
    {
        var profile = customerCommerce.GetProfile(CurrentAccountId());
        return profile is null ? Forbid() : View("HoSo", new CustomerProfileViewModel
        {
            FullName = profile.FullName,
            Phone = profile.Phone,
            Version = Convert.ToBase64String(profile.Version)
        });
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Đọc hoặc cập nhật hồ sơ; kiểm tra phiên bản để tránh ghi đè dữ liệu mới.
    public IActionResult Profile(CustomerProfileViewModel model)
    {
        if (!ModelState.IsValid) return View("HoSo", model);
        byte[] version;
        try { version = Convert.FromBase64String(model.Version); }
        catch (FormatException) { ModelState.AddModelError(string.Empty, "Phiên bản hồ sơ không hợp lệ. Hãy tải lại trang."); return View("HoSo", model); }
        if (!customerCommerce.UpdateProfile(CurrentAccountId(), model.FullName, model.Phone, version))
        {
            ModelState.AddModelError(string.Empty, "Hồ sơ vừa được cập nhật ở nơi khác. Hãy tải lại rồi thử lại.");
            var current = customerCommerce.GetProfile(CurrentAccountId());
            if (current is not null) model.Version = Convert.ToBase64String(current.Version);
            return View("HoSo", model);
        }
        TempData["CustomerNotice"] = "Đã cập nhật hồ sơ.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    // Giải thích: Tải sổ địa chỉ thuộc tài khoản khách hiện tại.
    public IActionResult Addresses() => View("SoDiaChi", new AddressBookViewModel { Addresses = customerCommerce.GetAddresses(CurrentAccountId()) });

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Tạo hoặc cập nhật địa chỉ trong phạm vi tài khoản sở hữu.
    public IActionResult SaveAddress(AddressBookViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Addresses = customerCommerce.GetAddresses(CurrentAccountId());
            return View("SoDiaChi", model);
        }
        var address = new CustomerAddress(model.AddressId, model.RecipientName, model.Phone, model.AddressLine,
            model.Ward, model.District, model.City, model.IsDefault);
        var saved = customerCommerce.SaveAddress(CurrentAccountId(), address);
        TempData[saved ? "CustomerNotice" : "CustomerError"] = saved ? "Đã lưu địa chỉ." : "Không thể lưu địa chỉ. Hãy tải lại và thử lại.";
        return RedirectToAction(nameof(Addresses));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Xóa mềm địa chỉ thuộc quyền sở hữu của khách hàng.
    public IActionResult DeleteAddress(int addressId)
    {
        var deleted = customerCommerce.DeleteAddress(CurrentAccountId(), addressId);
        TempData[deleted ? "CustomerNotice" : "CustomerError"] = deleted
            ? "Đã xóa địa chỉ."
            : "Không thể xóa địa chỉ đã được dùng trong đơn hàng.";
        return RedirectToAction(nameof(Addresses));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Thêm sản phẩm vào giỏ và báo lỗi nếu không đủ tồn.
    public IActionResult AddToCart(string productCode, int quantity = 1)
    {
        var error = customerCommerce.AddToCart(CurrentAccountId(), productCode, quantity);
        TempData[error is null ? "CustomerNotice" : "CustomerError"] = error ?? "Đã thêm sản phẩm vào giỏ hàng.";
        return RedirectToAction(nameof(Cart));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Đổi số lượng giỏ; yêu cầu AJAX trả JSON để tránh tải lại trang.
    public IActionResult UpdateCartQuantity(string productCode, int quantity)
    {
        var error = customerCommerce.UpdateCartQuantity(CurrentAccountId(), productCode, quantity);
        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            if (error is not null) return BadRequest(new { error });

            var cart = customerCommerce.GetCart(CurrentAccountId());
            var item = cart.FirstOrDefault(line => line.ProductCode == productCode);
            if (item is null) return NotFound();

            return Json(new
            {
                quantity = item.Quantity,
                maxQuantity = Math.Min(item.StockQuantity, 99),
                lineTotal = ShopData.Vnd(item.LineTotal),
                subtotal = ShopData.Vnd(cart.Sum(line => line.LineTotal))
            });
        }

        TempData[error is null ? "CustomerNotice" : "CustomerError"] = error ?? "Đã cập nhật số lượng.";
        return RedirectToAction(nameof(Cart));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Xóa sản phẩm khỏi giỏ của tài khoản hiện tại.
    public IActionResult RemoveFromCart(string productCode)
    {
        var removed = customerCommerce.RemoveFromCart(CurrentAccountId(), productCode);
        TempData[removed ? "CustomerNotice" : "CustomerError"] = removed
            ? "Đã xóa sản phẩm khỏi giỏ hàng."
            : "Không tìm thấy sản phẩm trong giỏ hàng.";
        return RedirectToAction(nameof(Cart));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Kiểm tra thông tin giao nhận và gửi yêu cầu tạo đơn.
    public IActionResult Checkout(CartPageViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Items = customerCommerce.GetCart(CurrentAccountId());
            model.Addresses = customerCommerce.GetAddresses(CurrentAccountId());
            return View("GioHang", model);
        }

        var result = customerCommerce.PlaceOrder(CurrentAccountId(), new CheckoutRequest(
            model.RequestKey, model.RecipientName, model.Phone, model.AddressLine, model.District, model.City,
            model.Ward, model.PaymentMethod, model.Note, model.SelectedAddressId, model.VoucherCode));
        if (!result.Success)
        {
            TempData["CustomerError"] = result.Error;
            return RedirectToAction(nameof(Cart));
        }

        TempData["CustomerNotice"] = $"Đặt hàng thành công. Mã đơn hàng: {result.OrderCode}.";
        return RedirectToAction(nameof(Orders));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Kiểm tra voucher và tính trước mức giảm cho giỏ hàng.
    public IActionResult ValidateVoucher(string code) => Json(customerCommerce.PreviewVoucher(CurrentAccountId(), code));

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    // Giải thích: Tải lịch sử đơn và bộ lọc của khách hiện tại.
    public IActionResult Orders(string? status) => View("DonHang", new CustomerOrdersPageViewModel
    {
        AllOrders = customerCommerce.GetOrders(CurrentAccountId()),
        StatusFilter = status
    });

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpGet]
    // Giải thích: Chỉ trả chi tiết đơn nếu đơn thuộc khách đang đăng nhập.
    public IActionResult OrderDetails(string orderCode)
    {
        var order = customerCommerce.GetOrders(CurrentAccountId()).SingleOrDefault(item => item.OrderCode == orderCode);
        return order is null ? NotFound() : View("ChiTietDonHang", order);
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Ghi nhận yêu cầu hủy để Admin phê duyệt.
    public IActionResult CancelOrder(string orderCode)
    {
        var outcome = customerCommerce.RequestOrderCancellation(CurrentAccountId(), orderCode);
        TempData[outcome == CustomerCancellationOutcome.Rejected ? "CustomerError" : "CustomerNotice"] = outcome switch
        {
            CustomerCancellationOutcome.Requested => "Đã gửi yêu cầu hủy. Đơn chỉ được hủy sau khi Admin phê duyệt.",
            _ => "Không thể hủy đơn hàng này vì đơn không còn ở trạng thái chờ duyệt."
        };
        return RedirectToAction(nameof(Orders));
    }

    // Giải thích: Lấy mã tài khoản từ claim của phiên xác thực.
    private int CurrentAccountId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
