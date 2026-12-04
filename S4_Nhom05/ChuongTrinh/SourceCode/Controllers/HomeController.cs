using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;
using SmartShop.Business.Services;
using SmartShop.Web.Models;

namespace SmartShop.Web.Controllers;

public sealed class HomeController(CatalogService catalog, ICustomerCommerceRepository customerCommerce) : Controller
{
    public override void OnActionExecuting(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context)
    {
        if (User.IsInRole(AccountRoles.Admin))
        {
            context.Result = RedirectToAction("Index", "Admin");
            return;
        }

        base.OnActionExecuting(context);
    }

    public IActionResult Index() => View(catalog.GetProducts());
    public IActionResult Products(string? q, string? category)
    {
        ViewBag.Query = q;
        ViewBag.Category = category;
        return View(catalog.GetProducts(q, category));
    }

    public IActionResult Detail(string id) => catalog.GetProduct(id) is { } product ? View(product) : NotFound();

    [Authorize(Roles = AccountRoles.Customer)]
    public IActionResult Cart()
    {
        var profile = customerCommerce.GetProfile(CurrentAccountId());
        if (profile is null) return Forbid();
        return View(new CartPageViewModel
        {
            Items = customerCommerce.GetCart(CurrentAccountId()),
            RecipientName = profile.FullName,
            Phone = profile.Phone
        });
    }

    [Authorize(Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AddToCart(string productCode, int quantity = 1)
    {
        var error = customerCommerce.AddToCart(CurrentAccountId(), productCode, quantity);
        TempData[error is null ? "CustomerNotice" : "CustomerError"] = error ?? "Đã thêm sản phẩm vào giỏ hàng.";
        return RedirectToAction(nameof(Cart));
    }

    [Authorize(Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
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

    [Authorize(Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RemoveFromCart(string productCode)
    {
        var removed = customerCommerce.RemoveFromCart(CurrentAccountId(), productCode);
        TempData[removed ? "CustomerNotice" : "CustomerError"] = removed
            ? "Đã xóa sản phẩm khỏi giỏ hàng."
            : "Không tìm thấy sản phẩm trong giỏ hàng.";
        return RedirectToAction(nameof(Cart));
    }

    [Authorize(Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Checkout(CartPageViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Items = customerCommerce.GetCart(CurrentAccountId());
            return View("Cart", model);
        }

        var result = customerCommerce.PlaceOrder(CurrentAccountId(), new CheckoutRequest(
            model.RecipientName, model.Phone, model.AddressLine, model.District, model.City,
            model.Ward, model.PaymentMethod, model.Note));
        if (!result.Success)
        {
            TempData["CustomerError"] = result.Error;
            return RedirectToAction(nameof(Cart));
        }

        TempData["CustomerNotice"] = $"Đặt hàng thành công. Mã đơn hàng: {result.OrderCode}.";
        return RedirectToAction(nameof(Orders));
    }

    [Authorize(Roles = AccountRoles.Customer)]
    public IActionResult Orders(string? status) => View(new CustomerOrdersPageViewModel
    {
        AllOrders = customerCommerce.GetOrders(CurrentAccountId()),
        StatusFilter = status
    });

    [Authorize(Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult CancelOrder(string orderCode)
    {
        var cancelled = customerCommerce.CancelPendingOrder(CurrentAccountId(), orderCode);
        TempData[cancelled ? "CustomerNotice" : "CustomerError"] = cancelled
            ? "Đã ghi nhận yêu cầu hủy đơn. Với đơn chuyển khoản, Admin sẽ đối chiếu trước khi chốt hủy."
            : "Không thể hủy đơn hàng này vì đơn không còn ở trạng thái chờ duyệt.";
        return RedirectToAction(nameof(Orders));
    }

    private int CurrentAccountId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
